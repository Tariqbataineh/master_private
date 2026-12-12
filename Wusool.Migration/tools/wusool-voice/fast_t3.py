"""A faster drop-in for Chatterbox's T3.inference (multilingual model, CFG batch of 2).

Same sampling as the library, step for step: CFG mix, the alignment-based EOS guard, repetition penalty,
temperature, min-p, top-p, multinomial. What changes is how each token's forward pass runs:

* SDPA attention for every layer. The library switches the whole backbone to eager attention and asks every layer for
  its attention maps, only to read three heads. Here those three heads' weights are recomputed from the query and the
  cached keys inside a hook on their own layers.
* A static KV cache and one CUDA graph for the single-token step, captured once and replayed per token. On the shared
  RTX 3070 this takes the backbone from about 42 ms to about 8 ms a token.
* The library adds three attention hooks per call and never removes them; nothing here registers per call.
"""
from __future__ import annotations

import logging

import torch
import torch.nn.functional as F
from transformers import StaticCache
from transformers.generation.logits_process import MinPLogitsWarper, RepetitionPenaltyLogitsProcessor, TopPLogitsWarper

from chatterbox.models.t3.inference.alignment_stream_analyzer import LLAMA_ALIGNED_HEADS, AlignmentStreamAnalyzer

log = logging.getLogger("wusool-voice.fast-t3")
# Frames (25 a second) allowed after the alignment reaches the last text tokens. The library's own long-tail check
# relies on attention it no longer receives under transformers 5, so without this a take can run on to the token cap.
TAIL_FRAMES = 30


def _rotate_half(x):
    a, b = x[..., : x.shape[-1] // 2], x[..., x.shape[-1] // 2:]
    return torch.cat((-b, a), dim=-1)


class _Analyzer(AlignmentStreamAnalyzer):
    """The library's EOS guard without its per-call hooks: attention rows are handed in by FastT3."""

    def __init__(self, text_tokens_slice, eos_idx):  # noqa: D401 - mirrors the parent's state, minus hooks
        self.text_tokens_slice = (i, j) = text_tokens_slice
        self.eos_idx = eos_idx
        self.alignment = torch.zeros(0, j - i)
        self.curr_frame_pos = 0
        self.text_position = 0
        self.started = False
        self.started_at = None
        self.complete = False
        self.completed_at = None
        self.generated_tokens = []
        self.last_aligned_attns = [None] * len(LLAMA_ALIGNED_HEADS)


class FastT3:
    def __init__(self, t3, max_len: int = 1000):
        self.t3 = t3
        self.tfmr = t3.tfmr
        self.tfmr.config._attn_implementation = "sdpa"
        self.tfmr.config.output_attentions = False
        self.device = next(t3.parameters()).device
        self.dtype = next(t3.parameters()).dtype
        self.max_len = max_len
        self.cache = StaticCache(config=self.tfmr.config, max_cache_len=max_len)
        self.key_pos = torch.arange(max_len, device=self.device)
        self.spy = {}  # head slot -> attention row(s) of the last forward pass, batch item 0 (the conditional one)
        for slot, (layer, head) in enumerate(LLAMA_ALIGNED_HEADS):
            self.tfmr.layers[layer].self_attn.register_forward_hook(self._spy(slot, layer, head), with_kwargs=True)
        self.graph = None

    def _spy(self, slot, layer, head):
        def hook(module, args, kwargs, output):
            hidden = args[0] if args else kwargs["hidden_states"]
            cos, sin = kwargs["position_embeddings"]
            positions = kwargs["cache_position"]
            b, t, _ = hidden.shape
            q = module.q_proj(hidden[:1]).view(1, t, -1, module.head_dim)[:, :, head]  # (1, t, d)
            q = q * cos[:1] + _rotate_half(q) * sin[:1]
            keys = self.cache.layers[layer].keys[:1, head // module.num_key_value_groups]  # (1, max_len, d)
            scores = (q.float() @ keys.float().transpose(-1, -2)) * module.scaling  # (1, t, max_len)
            scores = scores.masked_fill(self.key_pos[None, None, :] > positions[None, :, None], float("-inf"))
            self.spy[slot] = torch.softmax(scores, dim=-1)[0]  # (t, max_len)
        return hook

    def _step(self, embed, position):
        return self.tfmr(inputs_embeds=embed, past_key_values=self.cache, use_cache=True,
                         cache_position=position).last_hidden_state

    def _capture(self):
        self.static_embed = torch.zeros(2, 1, self.tfmr.config.hidden_size, device=self.device, dtype=self.dtype)
        self.static_pos = torch.zeros(1, dtype=torch.long, device=self.device)
        stream = torch.cuda.Stream()
        stream.wait_stream(torch.cuda.current_stream())
        with torch.cuda.stream(stream):
            for _ in range(3):
                self._step(self.static_embed, self.static_pos)
        torch.cuda.current_stream().wait_stream(stream)
        self.graph = torch.cuda.CUDAGraph()
        with torch.cuda.graph(self.graph):
            self.static_hidden = self._step(self.static_embed, self.static_pos)
        self.static_spy = dict(self.spy)

    def _attn_rows(self, rows, length):
        """The three heads' rows, cut to the real sequence length, on the CPU in one copy."""
        stacked = torch.stack([rows[s][:, :length] for s in range(len(LLAMA_ALIGNED_HEADS))]).cpu()
        return list(stacked)

    @torch.inference_mode()
    def inference(self, *, t3_cond, text_tokens, initial_speech_tokens=None, prepend_prompt_speech_tokens=None,
                  num_return_sequences=1, max_new_tokens=None, stop_on_eos=True, do_sample=True, temperature=0.8,
                  top_p=0.95, min_p=0.05, length_penalty=1.0, repetition_penalty=1.2, cfg_weight=0.5):
        t3, hp = self.t3, self.t3.hp
        text_tokens = torch.atleast_2d(text_tokens).to(dtype=torch.long, device=self.device)
        if initial_speech_tokens is None:
            initial_speech_tokens = hp.start_speech_token * torch.ones_like(text_tokens[:, :1])
        embeds, len_cond = t3.prepare_input_embeds(t3_cond=t3_cond, text_tokens=text_tokens,
                                                   speech_tokens=initial_speech_tokens, cfg_weight=cfg_weight)
        bos = torch.tensor([[hp.start_speech_token]], dtype=torch.long, device=self.device)
        bos_embed = t3.speech_emb(bos) + t3.speech_pos_emb.get_fixed_embedding(0)
        inputs = torch.cat([embeds, torch.cat([bos_embed, bos_embed])], dim=1).to(self.dtype)
        prefix = inputs.shape[1]
        max_new_tokens = min(max_new_tokens or hp.max_speech_tokens, self.max_len - prefix - 1)

        analyzer = _Analyzer((len_cond, len_cond + text_tokens.size(-1)), hp.stop_speech_token)
        rep = RepetitionPenaltyLogitsProcessor(penalty=float(repetition_penalty))
        min_p_warper, top_p_warper = MinPLogitsWarper(min_p=min_p), TopPLogitsWarper(top_p=top_p)

        self.cache.reset()
        hidden = self._step(inputs, torch.arange(prefix, device=self.device))
        if self.graph is None:
            self._capture()
            self.cache.reset()
            hidden = self._step(inputs, torch.arange(prefix, device=self.device))
        rows, length = self.spy, prefix
        generated = bos.clone()
        predicted = []
        for i in range(max_new_tokens):
            logits = t3.speech_head(hidden[:, -1:]).float()[:, -1, :]
            cond, uncond = logits[0:1], logits[1:2]
            logits = cond + cfg_weight * (cond - uncond)
            analyzer.last_aligned_attns = self._attn_rows(rows, length)
            logits = analyzer.step(logits, next_token=generated[0, -1].item())
            if analyzer.completed_at is not None and analyzer.alignment.shape[0] - analyzer.completed_at > TAIL_FRAMES:
                # The text is fully read (alignment reached its last tokens) and speech keeps going: end it here.
                logits = torch.full_like(logits, -(2 ** 15))
                logits[..., hp.stop_speech_token] = 2 ** 15
            ids = generated[:1]
            logits = rep(ids, logits)
            if temperature != 1.0:
                logits = logits / temperature
            logits = top_p_warper(ids, min_p_warper(ids, logits))
            next_token = torch.multinomial(torch.softmax(logits, dim=-1), num_samples=1)
            predicted.append(next_token)
            generated = torch.cat([generated, next_token], dim=1)
            if stop_on_eos and next_token.item() == hp.stop_speech_token:
                break
            embed = t3.speech_emb(next_token) + t3.speech_pos_emb.get_fixed_embedding(i + 1)
            self.static_embed.copy_(torch.cat([embed, embed]).to(self.dtype))
            self.static_pos.fill_(prefix + i)
            self.graph.replay()
            hidden, rows, length = self.static_hidden, self.static_spy, prefix + i + 1
        return torch.cat(predicted, dim=1)


def install(model, max_len: int = 1000) -> FastT3:
    """Route model.t3.inference through FastT3. Returns it so callers can keep a handle."""
    fast = FastT3(model.t3, max_len=max_len)
    model.t3.inference = fast.inference
    return fast
