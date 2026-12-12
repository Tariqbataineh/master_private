"""Prepares Arabic reply text for an eloquent Modern Standard Arabic reading.

1. Numbers become Standard-Arabic words (nominative: "خمسة وستون", not the colloquial "خمسة وستين").
2. Every word gets full diacritics from the CATT model, so the voice never has to guess vowels.
3. Punctuation is kept (the diacritizer drops it), because commas and full stops give the reading its pauses.
4. Names the diacritizer cannot know (Wusool, Amman, Irbid...) come from a small fixed lexicon.
"""
import re

_ONES = ["صفر", "واحد", "اثنان", "ثلاثة", "أربعة", "خمسة", "ستة", "سبعة", "ثمانية", "تسعة", "عشرة",
         "أحد عشر", "اثنا عشر", "ثلاثة عشر", "أربعة عشر", "خمسة عشر", "ستة عشر", "سبعة عشر", "ثمانية عشر", "تسعة عشر"]
_TENS = {2: "عشرون", 3: "ثلاثون", 4: "أربعون", 5: "خمسون", 6: "ستون", 7: "سبعون", 8: "ثمانون", 9: "تسعون"}
_HUNDREDS = {1: "مئة", 2: "مئتان", 3: "ثلاثمئة", 4: "أربعمئة", 5: "خمسمئة", 6: "ستمئة", 7: "سبعمئة", 8: "ثمانمئة", 9: "تسعمئة"}

# Bare spelling -> fully vowelled spelling, applied after the diacritizer.
LEXICON = {
    "وصول": "وُصُول",
    "عمان": "عَمَّان",
    "إربد": "إِرْبِد",
    "اربد": "إِرْبِد",
    "الزرقاء": "الزَّرْقَاء",
    "العقبة": "الْعَقَبَة",
    "مخصص": "مُخَصَّصٌ",
    "مخصصة": "مُخَصَّصَةٌ",
}

_HARAKAT = re.compile(r"[ً-ْٰ]")
_ARABIC_WORD = re.compile(r"[ء-غف-يً-ْٰ]+")


def number_words(n: int) -> str:
    if n < 20:
        return _ONES[n]
    if n < 100:
        tens, ones = divmod(n, 10)
        return _TENS[tens] if not ones else f"{_ONES[ones]} و{_TENS[tens]}"
    if n < 1000:
        hundreds, rest = divmod(n, 100)
        return _HUNDREDS[hundreds] if not rest else f"{_HUNDREDS[hundreds]} و{number_words(rest)}"
    if n < 1_000_000:
        thousands, rest = divmod(n, 1000)
        head = {1: "ألف", 2: "ألفان"}.get(thousands) or (
            f"{_ONES[thousands]} آلاف" if thousands <= 10 else f"{number_words(thousands)} ألفًا")
        return head if not rest else f"{head} و{number_words(rest)}"
    return " ".join(_ONES[int(d)] for d in str(n))


def _time(match: re.Match) -> str:
    hour, minute = int(match.group(1)), int(match.group(2))
    if minute == 0:
        return number_words(hour)
    if minute == 30:
        return f"{number_words(hour)} والنصف"
    if minute == 15:
        return f"{number_words(hour)} والربع"
    return f"{number_words(hour)} و{number_words(minute)} دقيقة"


def clean(text: str) -> str:
    text = (text or "").translate(str.maketrans("٠١٢٣٤٥٦٧٨٩", "0123456789"))
    text = re.sub(r"\b(\d{1,2}):(\d{2})\b", _time, text)
    text = re.sub(r"(\d+)\s*%", lambda m: f"{number_words(int(m.group(1)))} بالمئة", text)
    text = re.sub(r"\d+", lambda m: number_words(int(m.group())), text)
    text = re.sub(r"[*_#`~<>\[\]{}|\\^=+@]", " ", text)
    text = re.sub(r"[()«»\"“”]", "،", text)
    text = re.sub(r"\s*[—–]\s*", "، ", text)
    text = re.sub(r"[:؛]", "،", text)
    text = re.sub(r"\s+", " ", text).strip()
    if text and text[-1] not in ".!؟?":
        text += "."
    return text


def sentences(text: str) -> list[str]:
    return [p for p in re.split(r"(?<=[.!؟?])\s+", clean(text)) if p.strip()]


class Diacritizer:
    def __init__(self):
        from catt_tashkeel import CATTEncoderDecoder
        self.model = CATTEncoderDecoder()

    def __call__(self, sentence: str) -> str:
        words = _ARABIC_WORD.findall(sentence)
        if not words:
            return sentence
        voweled = self.model.do_tashkeel(" ".join(words), verbose=False).split()
        if len(voweled) != len(words):  # alignment lost: keep the bare text rather than misplace vowels
            voweled = words
        it = iter(voweled)

        def put(match: re.Match) -> str:
            word = next(it)
            bare = _HARAKAT.sub("", match.group())
            if bare in LEXICON:
                return LEXICON[bare]
            for prefix, voweled_prefix in (("و", "وَ"), ("ب", "بِ"), ("ل", "لِ"), ("في", "فِي ")):
                if bare.startswith(prefix) and bare[len(prefix):] in LEXICON:
                    return voweled_prefix + LEXICON[bare[len(prefix):]]
            return word

        return _ARABIC_WORD.sub(put, sentence)
