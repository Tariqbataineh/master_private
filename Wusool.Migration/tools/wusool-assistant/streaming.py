"""Cuts a reply that the model is still writing into sentences that can be spoken at once.

The model writes the reply token by token. The first sentence is complete long before the last one, so the
voice can start on it while the model keeps writing. Nothing here decides what is true: the finished reply still
goes through every check in brain.plan, and the browser compares what was spoken with that final reply.
"""
from __future__ import annotations

import re

_END = re.compile(r"(?<=[.!?؟۔؛])\s+")
_CLAUSE = re.compile(r"(?<=[،,])\s+")
_MARKUP = re.compile(r"[*_#`>]+|^\s*[-•]\s+", re.M)


def speakable(text: str) -> str:
    """The part of the model output that is plain words: no thinking block, no tool call, no markdown."""
    if "<think>" in text and "</think>" not in text:
        return ""  # still thinking: nothing to say yet
    text = re.sub(r"<think>.*?</think>", "", text, flags=re.S).split("</think>")[-1]
    cut = text.find("<")
    if cut >= 0:
        text = text[:cut]  # a tool call starts with a tag: from there on it is not for the ear
    return _MARKUP.sub("", text)


class SentenceStreamer:
    """feed() gets the whole text so far after every token; emit() gets each finished sentence once.

    `veto(sentence)` returning true stops all speech for the turn: a sentence that claims something was done
    must not be spoken before the checks have seen the whole reply. emit() returning False means nobody is
    listening any more, and feed() then returns False so the caller stops generating.
    """

    def __init__(self, emit, veto=None, min_chars: int = 8, gone=None):
        self._emit, self._veto, self._min, self._gone = emit, veto, min_chars, gone
        self._ticks = 0
        self._pos = 0  # how much of speakable text was already handed out
        self.sentences: list[str] = []
        self.blocked = False
        self.alive = True

    @property
    def spoken(self) -> str:
        return " ".join(self.sentences)

    def _send(self, sentence: str) -> None:
        sentence = sentence.strip()
        if not sentence or self.blocked:
            return
        if self._veto is not None and self._veto(sentence):
            self.blocked = True
            return
        self.sentences.append(sentence)
        if self._emit(sentence) is False:
            self.alive = False

    def _next_cut(self, rest: str) -> int:
        """Where the next speakable piece of `rest` ends (0 if it is not finished yet)."""
        # A sentence is finished when its end mark is followed by a space: "3.5" stays whole.
        end = _END.search(rest)
        if end and len(rest[:end.start()].strip()) >= self._min:
            return end.end()
        if not self.sentences:
            # The first sound decides how long the user waits: speak the first clause once it is long enough.
            clause = _CLAUSE.search(rest)
            if clause and clause.start() >= 12 and len(rest[:clause.start()].split()) >= 3:
                return clause.end()
        return 0

    def feed(self, text: str) -> bool:
        # Has the page hung up (barge-in, a newer request, a closed tab)? Look every few tokens, so a reply nobody is waiting for
        # stops being generated within a fraction of a second instead of at its next finished sentence.
        self._ticks += 1
        if self._gone is not None and self._ticks % 4 == 0 and self._gone():
            self.alive = False
            return False
        words = speakable(text)
        while self.alive and not self.blocked:
            rest = words[self._pos:]
            cut = self._next_cut(rest)
            if not cut:
                break
            self._pos += cut
            self._send(rest[:cut])
        return self.alive

    def finish(self, text: str) -> None:
        """The model stopped: say what is left, unless something was held back."""
        words = speakable(text)
        rest = words[self._pos:]
        self._pos = len(words)
        if self.alive and not self.blocked:
            self._send(rest)
