"""In-process language model (llama.cpp through llama-cpp-python): no Ollama needed.

It reads the same GGUF file Ollama already downloaded, renders the model's own chat template with
thinking switched off, and returns the reply in the shape brain.plan() expects.
"""
from __future__ import annotations

import contextlib
import ctypes
import glob
import hashlib
import json
import logging
import os
import re
import threading
import time
from collections import OrderedDict
from pathlib import Path

import gpu
import gpu_mutex

log = logging.getLogger(__name__)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
MODEL_TAG = os.environ.get("WUSOOL_LLM_TAG", "qwen3.5/4b")
N_CTX = int(os.environ.get("WUSOOL_LLM_CTX", "6144"))
_STATE: dict = {"model": None, "template": None, "error": None}
_LOCK = threading.Lock()


def gguf_path() -> str | None:
    explicit = os.environ.get("WUSOOL_GGUF")
    if explicit and os.path.isfile(explicit):
        return explicit
    family, _, tag = MODEL_TAG.partition("/")
    # A copy kept with the project, so removing Ollama or its models does not stop the assistant.
    kept = os.path.join(ROOT, ".runtime", "models", f"{family}-{tag}.gguf")
    if os.path.isfile(kept):
        return kept
    store = os.path.join(os.environ.get("OLLAMA_MODELS") or os.path.expanduser("~/.ollama/models"))
    manifest = os.path.join(store, "manifests", "registry.ollama.ai", "library", family, tag)
    try:
        with open(manifest, encoding="utf-8") as handle:
            layers = json.load(handle)["layers"]
        for layer in layers:
            if str(layer.get("mediaType", "")).endswith(".model"):
                path = os.path.join(store, "blobs", layer["digest"].replace(":", "-"))
                return path if os.path.isfile(path) else None
    except (OSError, ValueError, KeyError):
        return None
    return None


def _dll_dirs() -> None:
    # The CUDA runtime libraries shipped with a voice environment's torch: the current voice, or the older one.
    for pattern in [os.path.join(ROOT, ".runtime", name, "venv", "Lib", "site-packages", "torch", "lib") for name in ("omnivoice", "chatterbox")]:
        for directory in glob.glob(pattern):
            try:
                os.add_dll_directory(directory)
            except (OSError, AttributeError):
                pass
            os.environ["PATH"] = directory + os.pathsep + os.environ.get("PATH", "")


def _load_cuda_model(path: str):
    from llama_cpp import Llama, llama_cpp

    if not llama_cpp.llama_supports_gpu_offload():
        raise RuntimeError("The installed llama.cpp runtime does not support GPU offload")

    class TensorBufferOverride(ctypes.Structure):
        _fields_ = [("pattern", ctypes.c_char_p), ("buffer_type", ctypes.c_void_p)]

    # llama-cpp-python exposes the native parameter but has no constructor option for it.
    backend = ctypes.CDLL(str(Path(llama_cpp.__file__).parent / "lib" / "ggml-cuda.dll"))
    cuda_buffer_type = backend.ggml_backend_cuda_buffer_type
    cuda_buffer_type.argtypes = [ctypes.c_int]
    cuda_buffer_type.restype = ctypes.c_void_p
    device_buffer = cuda_buffer_type(0)
    if not device_buffer:
        raise RuntimeError("CUDA device 0 has no model buffer")
    overrides = (TensorBufferOverride * 2)(TensorBufferOverride(rb"^token_embd\.weight$", device_buffer))
    native_defaults = llama_cpp.llama_model_default_params

    def cuda_defaults():
        params = native_defaults()
        params.tensor_buft_overrides = ctypes.addressof(overrides)
        return params

    # The model ties its input and output embeddings: llama.cpp already keeps the output copy on the GPU, so this
    # override adds a second 0.5 GB copy of the table. On an 8 GB card shared with speech, voice and vision that
    # pushes model weights into shared system memory and makes every step several times slower. Off by default.
    if os.environ.get("WUSOOL_LLM_EMBED_GPU") == "1":
        llama_cpp.llama_model_default_params = cuda_defaults
    try:
        model = Llama(model_path=path, n_gpu_layers=int(os.environ.get("WUSOOL_LLM_GPU_LAYERS", "-1")), n_ctx=N_CTX, n_batch=int(os.environ.get("WUSOOL_LLM_BATCH", "256")),
                      flash_attn=True, offload_kqv=True, op_offload=True,
                      verbose=os.environ.get("WUSOOL_LLM_GPU_DIAGNOSTICS") == "1")
    finally:
        llama_cpp.llama_model_default_params = native_defaults
    model.model_params.tensor_buft_overrides = None  # The native loader consumes the overrides during construction.
    return model


def load():
    """Loads the model once; returns it, or None when this backend is unavailable."""
    if _STATE["model"] is not None or _STATE["error"]:
        return _STATE["model"]
    with _LOCK:
        if _STATE["model"] is not None or _STATE["error"]:
            return _STATE["model"]
        try:
            path = gguf_path()
            if not path:
                raise FileNotFoundError("model file not found")
            _dll_dirs()
            model = _load_cuda_model(path)
            template = (model.metadata or {}).get("tokenizer.chat_template")
            if not template:
                raise ValueError("no chat template in the model file")
            compiled_template = _compile_template(template)
            model.create_completion("ok", max_tokens=1)  # warm-up
            _STATE["template"] = compiled_template
            _STATE["model"] = model
        except Exception as error:
            _STATE["error"] = f"{type(error).__name__}: {error}"
            _STATE["model"] = None
        return _STATE["model"]


def ready() -> bool:
    return _STATE["model"] is not None


def error() -> str | None:
    return _STATE["error"]


def _compile_template(source: str):
    from jinja2.sandbox import ImmutableSandboxedEnvironment

    def raise_exception(message):
        raise ValueError(message)

    env = ImmutableSandboxedEnvironment(trim_blocks=True, lstrip_blocks=True)
    env.filters["tojson"] = lambda value, **_: json.dumps(value, ensure_ascii=False)
    env.globals["raise_exception"] = raise_exception
    return env.from_string(source)


def _render(messages: list, tools: list | None) -> str:
    return _STATE["template"].render(messages=messages, tools=tools or None, add_generation_prompt=True,
                                     enable_thinking=False, bos_token="", eos_token="", add_vision_id=False)


_CALL = re.compile(r"<tool_call>(.*?)(?:</tool_call>|$)", re.S)
_FUNCTION = re.compile(r"<function=([A-Za-z0-9_]+)>(.*?)(?:</function>|$)", re.S)
_PARAM = re.compile(r"<parameter=([A-Za-z0-9_]+)>\n?(.*?)\n?</parameter>", re.S)


def _value(text: str):
    text = text.strip()
    if text in ("True", "False"):  # the model writes Python-style booleans
        return text == "True"
    try:
        return json.loads(text)
    except ValueError:
        return text


def parse(output: str) -> tuple[str, list]:
    """Splits the model output into spoken text and tool calls (XML or JSON style)."""
    text = re.sub(r"<think>.*?</think>", "", output, flags=re.S)
    text = text.split("</think>")[-1]
    calls = []
    for block in _CALL.findall(text):
        found = _FUNCTION.search(block)
        if found:
            calls.append({"function": {"name": found.group(1),
                                       "arguments": {k: _value(v) for k, v in _PARAM.findall(found.group(2))}}})
            continue
        try:
            data = json.loads(block.strip())
            calls.append({"function": {"name": data.get("name", ""), "arguments": data.get("arguments") or {}}})
        except ValueError:
            pass
    spoken = _CALL.sub("", text).replace("<|im_end|>", "").strip()
    return spoken, calls


def _fit_prompt(model, messages, tools, requested):
    # Keep policy, tool schemas, the latest user turn and its tool results intact.
    # Remove only whole older turns; never truncate a tool result or user request.
    messages = list(messages)
    latest = max((i for i, m in enumerate(messages) if m.get("role") == "user"), default=-1)
    if latest < 0:
        raise RuntimeError("no user turn")
    cap = model.n_ctx()
    budget = max(1, min(requested, cap // 4))
    while True:
        prompt = _render(messages, tools)
        count = len(model.tokenize(prompt.encode("utf-8"), add_bos=True, special=True))
        if count + budget + 16 <= cap:
            return prompt, budget
        users = [i for i, m in enumerate(messages) if m.get("role") == "user"]
        if len(users) < 2:
            # Fail closed rather than omit safety or booking context.
            raise RuntimeError("current request exceeds model context")
        del messages[users[0]:users[1]]


# ---- reuse of the unchanging start of the prompt --------------------------------------------------------------
# Qwen 3.5 is a hybrid (attention + recurrent) model, so llama.cpp cannot rewind it to "just after the instructions":
# every request re-read the whole prompt (tools + rules, thousands of tokens). Instead the model state is saved right
# after the unchanging part and restored for the next request. A failure here only means a slower, normal evaluation.
_SNAPSHOTS: "OrderedDict[str, tuple]" = OrderedDict()
_SNAPSHOT_LIMIT = int(os.environ.get("WUSOOL_LLM_SNAPSHOTS", "14"))
_MIN_PREFIX = 256


def _reuse_prefix(model, tokens: list, prefix_text: str) -> int:
    """Leaves the model holding the first tokens of `tokens`; returns how many do not need to be read again."""
    if not _SNAPSHOT_LIMIT or not prefix_text:
        return 0
    try:
        head = model.tokenize(prefix_text.encode("utf-8"), add_bos=False, special=True)
        length = 0
        for a, b in zip(head, tokens):
            if a != b:
                break
            length += 1
        length = min(length, len(tokens) - 1)
        # Cut on a batch boundary: an unaligned cut changes this model's logits (verified: up to 1.5, enough to
        # change the chosen tool), while an aligned one is identical to reading the whole prompt at once.
        length -= length % model.n_batch
        if length < _MIN_PREFIX:
            return 0
        from llama_cpp import llama_cpp as native
        key = hashlib.sha256(json.dumps(tokens[:length]).encode()).hexdigest()
        snapshot = _SNAPSHOTS.get(key)
        context = model._ctx.ctx
        if snapshot is None:
            model.reset()
            model.eval(tokens[:length])
            size = native.llama_state_get_size(context)
            buffer = (ctypes.c_uint8 * int(size))()
            written = native.llama_state_get_data(context, buffer, size)
            if not 0 < written <= size:
                raise RuntimeError("state could not be saved")
            _SNAPSHOTS[key] = (buffer, written)
            while len(_SNAPSHOTS) > _SNAPSHOT_LIMIT:
                _SNAPSHOTS.popitem(last=False)
        else:
            _SNAPSHOTS.move_to_end(key)
            buffer, written = snapshot
            if native.llama_state_set_data(context, buffer, written) != written:
                raise RuntimeError("state could not be restored")
            model.input_ids[:length] = tokens[:length]
            model.n_tokens = length
            model._requires_eval = True
        return length
    except Exception as failure:  # never let an optimisation break an answer
        log.warning("Prompt reuse unavailable: %s: %s", type(failure).__name__, failure)
        _SNAPSHOTS.clear()
        model.reset()
        return 0


class Aborted(RuntimeError):
    """The model stopped before finishing because nobody was waiting (Cancelled) or the time allowed ran out (DeadlineExceeded)."""


class Cancelled(Aborted):
    pass


class DeadlineExceeded(Aborted, TimeoutError):
    pass


INFERENCE_DEADLINE_S = float(os.environ.get("WUSOOL_LLM_DEADLINE_S", "75"))
_SCOPE = threading.local()


@contextlib.contextmanager
def request_scope(cancel=None, deadline_s: float | None = None):
    """Everything the model does for one request is bounded: `cancel()` true (the client hung up or a newer request replaced this
    one) or `deadline_s` elapsed stops generation at the next token and frees the card. One scope covers all model calls of the request."""
    previous = getattr(_SCOPE, "value", None)
    _SCOPE.value = (cancel, time.monotonic() + (INFERENCE_DEADLINE_S if deadline_s is None else deadline_s))
    try:
        yield
    finally:
        _SCOPE.value = previous


@contextlib.contextmanager
def _card():
    """The card's time is shared with the voice process: wait (bounded, cancellable) until it is not generating."""
    value = getattr(_SCOPE, "value", None)
    try:
        with gpu_mutex.hold(25.0, cancel=value[0] if value else None):
            yield
    except gpu_mutex.Timeout as why:
        if str(why) == "cancelled":
            raise Cancelled("client gone")
        raise gpu.Busy("the voice is using the card", retry_after=2)


def _check_scope() -> None:
    value = getattr(_SCOPE, "value", None)
    if value is None:
        return
    cancel, deadline = value
    if cancel is not None and cancel():
        raise Cancelled("client gone")
    if time.monotonic() > deadline:
        raise DeadlineExceeded("inference deadline")


def classify(instructions: str, text: str, labels: list[str]) -> str:
    """One of `labels`, decided by the model. A grammar makes any other output impossible."""
    model = load()
    if model is None:
        raise RuntimeError(_STATE["error"] or "llm unavailable")
    from llama_cpp import LlamaGrammar

    grammar = LlamaGrammar.from_string("root ::= " + " | ".join(json.dumps(label) for label in labels), verbose=False)
    _check_scope()
    with gpu.LLM.use(gpu.PLAN, timeout=30, kind="classify"), _LOCK, _card():
        _check_scope()
        prompt, _ = _fit_prompt(model, [{"role": "system", "content": instructions}, {"role": "user", "content": text[:600]}], None, 12)
        tokens = model.tokenize(prompt.encode("utf-8"), add_bos=True, special=True)
        end = prompt.find(instructions) + len(instructions) if instructions in prompt else 0
        _reuse_prefix(model, tokens, prompt[:end])
        result = model.create_completion(tokens, max_tokens=12, temperature=0.0, grammar=grammar,
                                         stop=["<|im_end|>", "<|endoftext|>"])
    return result["choices"][0]["text"].strip()


def chat(body: dict, on_token=None) -> dict:
    model = load()
    if model is None:
        raise RuntimeError(_STATE["error"] or "llm unavailable")
    options = body.get("options") or {}
    _check_scope()
    with gpu.LLM.use(gpu.PLAN, timeout=30, kind="chat"), _LOCK, _card():
        _check_scope()  # the line may have been long: do not start work nobody waits for
        started = time.perf_counter()
        prompt, budget = _fit_prompt(model, body["messages"], body.get("tools"), int(options.get("num_predict", 220)))
        tokens = model.tokenize(prompt.encode("utf-8"), add_bos=True, special=True)
        stable = body.get("stable") or ""
        end = prompt.find(stable) + len(stable) if stable and stable in prompt else 0
        fitted = time.perf_counter()
        reused = _reuse_prefix(model, tokens, prompt[:end])
        restored = time.perf_counter()
        perf = _perf(model, reset=True)
        settings = dict(max_tokens=budget, temperature=float(options.get("temperature", 0.2)),
                        top_p=0.9, stop=["<|im_end|>", "<|endoftext|>"])
        # Always generated piece by piece, so the request's cancel/deadline is looked at on every token (one token is tens of
        # milliseconds when healthy; a stall is therefore stopped within one token, not at the end of the answer).
        # on_token(text so far) returning False stops it early, as before.
        written, count = "", 0
        for chunk in model.create_completion(tokens, stream=True, **settings):
            written += chunk["choices"][0]["text"]
            count += 1
            _check_scope()
            if on_token is not None and on_token(written) is False:
                break
        result = {"choices": [{"text": written}], "usage": {"completion_tokens": count}}
        perf = _perf(model)
        done = time.perf_counter()
    spoken, calls = parse(result["choices"][0]["text"])
    usage = result.get("usage") or {}
    # Timings only (never text), so slow steps can be traced to prompt reading, writing or state restore.
    timing = {"fit_ms": round((fitted - started) * 1000), "restore_ms": round((restored - fitted) * 1000),
              "completion_ms": round((done - restored) * 1000), **perf}
    return {"message": {"content": spoken, "tool_calls": calls},
            "usage": {"prompt": len(tokens), "reused": reused, "completion": usage.get("completion_tokens"), "timing": timing}}


def _perf(model, reset: bool = False) -> dict:
    """llama.cpp's own counters for the last completion: tokens read/written and the time each took."""
    try:
        from llama_cpp import llama_cpp as native
        if reset:
            native.llama_perf_context_reset(model._ctx.ctx)
            return {}
        data = native.llama_perf_context(model._ctx.ctx)
        return {"read_tokens": data.n_p_eval, "read_ms": round(data.t_p_eval_ms), "written_tokens": data.n_eval, "write_ms": round(data.t_eval_ms)}
    except Exception:  # telemetry must never break an answer
        return {}
