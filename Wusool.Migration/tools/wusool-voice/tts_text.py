"""Prepares reply text for the speech engine so it is pronounced clearly.

Digits become spoken Arabic words, symbols and emoji are dropped, and the sentence gets a clean ending.
"""
import re

_ONES = ["صفر", "واحد", "اثنين", "ثلاثة", "أربعة", "خمسة", "ستة", "سبعة", "ثمانية", "تسعة", "عشرة",
         "أحد عشر", "اثنا عشر", "ثلاثة عشر", "أربعة عشر", "خمسة عشر", "ستة عشر", "سبعة عشر", "ثمانية عشر", "تسعة عشر"]
_TENS = {2: "عشرين", 3: "ثلاثين", 4: "أربعين", 5: "خمسين", 6: "ستين", 7: "سبعين", 8: "ثمانين", 9: "تسعين"}
_HUNDREDS = {1: "مئة", 2: "مئتين", 3: "ثلاث مئة", 4: "أربع مئة", 5: "خمس مئة", 6: "ست مئة", 7: "سبع مئة", 8: "ثمان مئة", 9: "تسع مئة"}


def number_words(n: int) -> str:
    if n < 0:
        return "ناقص " + number_words(-n)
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
        if thousands == 1:
            head = "ألف"
        elif thousands == 2:
            head = "ألفين"
        elif thousands <= 10:
            head = f"{_ONES[thousands]} آلاف"
        else:
            head = f"{number_words(thousands)} ألف"
        return head if not rest else f"{head} و{number_words(rest)}"
    return " ".join(_ONES[int(d)] for d in str(n))  # very large numbers: digit by digit


_EASTERN = str.maketrans("٠١٢٣٤٥٦٧٨٩", "0123456789")
_TIME = re.compile(r"\b(\d{1,2}):(\d{2})\b")
_NUMBER = re.compile(r"\d+")


def _time(match: re.Match) -> str:
    hour, minute = int(match.group(1)), int(match.group(2))
    return number_words(hour) if minute == 0 else f"{number_words(hour)} و{number_words(minute)} دقيقة"


def normalize(text: str) -> str:
    text = (text or "").translate(_EASTERN)
    text = _TIME.sub(_time, text)
    text = text.replace("%", " بالمئة ")
    text = _NUMBER.sub(lambda m: number_words(int(m.group())) if len(m.group()) <= 7 else " ".join(m.group()), text)
    text = re.sub(r"[*_#`~<>\[\]{}|\\^=+@]", " ", text)           # markdown and code symbols
    text = re.sub(r"[()«»\"“”]", "،", text)                        # brackets become a short pause
    text = re.sub(r"\s*[—–-]\s*", "، ", text)                      # dashes become a pause
    text = re.sub(r"[^\w\s.,،؛؟?!:'’]", " ", text, flags=re.UNICODE)  # emoji and other symbols
    text = re.sub(r"[:؛]", "،", text)
    text = re.sub(r"[ \t]+", " ", text)
    text = re.sub(r"\s*،(\s*،)+", "،", text)
    text = re.sub(r"\s+([،.!؟?])", r"\1", text)
    text = re.sub(r"([،.])\s*،+", r"\1", text)
    text = re.sub(r"،\s*([.!؟?])", r"\1", text)
    text = re.sub(r"،(?=\S)", "، ", text)
    text = text.strip(" ،")
    if text and text[-1] not in ".!؟?":
        text += "."
    return text
