"""Second deterministic layer, tried after router.route and before the language model.

It handles what a fixed sentence list cannot: Jordanian fillers ("لو سمحت", "تبعي", "شوي"), a date or
time inside the sentence, a branch name, and follow-ups against the server-signed selection.

Rules of the road:
  * the whole sentence must be understood - one unexplained word and the model decides instead;
  * names are passed on exactly as the user said them; the server resolves them to records;
  * nothing here changes data: booking changes still end in a confirmation card.
"""
from __future__ import annotations

import datetime
import re

import router

_DIGITS = str.maketrans("٠١٢٣٤٥٦٧٨٩۰۱۲۳۴۵۶۷۸۹", "01234567890123456789")
_MARKS = re.compile("[ً-ٰٟـ]")
_TOKEN = re.compile(r"\d{4}[-/]\d{1,2}[-/]\d{1,2}|\d{1,2}:\d{2}|\w+")
_NEGATION = {"لا", "مش", "ما", "بلاش", "not", "dont", "don", "never"}


def _call(name, **arguments):
    return {"reply": "", "tool_calls": [{"name": name, "arguments": arguments}]}


def _say(ar, en, language):
    return {"reply": ar if language == "ar" else en, "tool_calls": []}


# ------------------------------------------------------------------ tokens that remember the user's own spelling
class Sentence:
    """Normalized text for matching, with a way back to the exact words the user typed."""

    def __init__(self, text: str):
        original = _MARKS.sub("", (text or "").translate(_DIGITS))
        pairs = []
        for match in _TOKEN.finditer(original):
            word = match.group()
            norm = word if any(c in word for c in "-/:") else router.normalize(word)
            # "الqr" and "الfont" are one typed token: split the Arabic article off the English word.
            glued = re.fullmatch(r"(ال|ع|ب)([a-z]+)", norm)
            if glued:
                pairs += [(glued[1], glued[1]), (word[len(glued[1]):], glued[2])]
            elif norm:
                pairs.append((word, norm))
        self.pairs = _strip_fillers(pairs)
        self.text = " ".join(n for _, n in self.pairs)

    def original(self, start: int, end: int) -> str:
        """The user's own spelling of text[start:end]."""
        position, words = 0, []
        for word, norm in self.pairs:
            if position < end and position + len(norm) > start:
                words.append(word)
            position += len(norm) + 1
        return " ".join(words)

    def named(self, match: re.Match, group: str) -> str:
        return self.original(*match.span(group))


_LEADING = ("يا وصول", "لو سمحت", "من فضلك", "رجاء", "ممكن", "بدي", "اريد ان", "اريد", "ارغب في", "ارغب ب", "حاب", "حابه",
            "hey wusool", "please", "can you", "could you", "i want to", "i would like to", "i d like to", "i need to")
_TRAILING = ("لو سمحت", "من فضلك", "please", "شوي", "شويه", "هسا", "هلا", "بالموقع", "تبعي", "تبعتي", "تبعيتي", "تاعي", "الخاصه بي")


def _strip_fillers(pairs):
    def words(phrase):
        return phrase.split()
    changed = True
    while changed:
        changed = False
        norms = [n for _, n in pairs]
        for phrase in _LEADING:
            part = words(phrase)
            if len(norms) > len(part) and norms[:len(part)] == part:
                pairs, changed = pairs[len(part):], True
                break
        norms = [n for _, n in pairs]
        for phrase in _TRAILING:
            part = words(phrase)
            if len(norms) > len(part) and norms[-len(part):] == part:
                pairs, changed = pairs[:-len(part)], True
                break
    return pairs


# ------------------------------------------------------------------ dates and times inside a sentence
_WEEKDAYS = {"الاثنين": 0, "اثنين": 0, "الثلاثاء": 1, "التلاتا": 1, "الثلاثا": 1, "ثلاثاء": 1, "الاربعاء": 2, "الاربعا": 2, "اربعاء": 2,
             "الخميس": 3, "خميس": 3, "الجمعه": 4, "جمعه": 4, "السبت": 5, "سبت": 5, "الاحد": 6, "احد": 6,
             "monday": 0, "tuesday": 1, "wednesday": 2, "thursday": 3, "friday": 4, "saturday": 5, "sunday": 6}
_RELATIVE = {"بعد بكرا": 2, "بعد بكره": 2, "بعد غد": 2, "day after tomorrow": 2, "اول امبارح": -2, "امبارح": -1, "مبارح": -1,
             "البارح": -1, "امس": -1, "yesterday": -1, "بكرا": 1, "بكره": 1, "غدا": 1, "الغد": 1, "tomorrow": 1,
             "اليوم": 0, "today": 0}
_NAMES = "|".join(sorted(map(re.escape, [*_RELATIVE, *_WEEKDAYS]), key=len, reverse=True))
# Optional joined preposition (ل / لل / ع) and a spoken one ("ليوم", "الى يوم", "on", "next").
_DATE = re.compile(
    r"(?<!\w)(?:(?:الي يوم|الي|علي يوم|ليوم|يوم|بتاريخ|on|to|for|next) )?"
    r"(?:(?P<iso>\d{4}[-/]\d{1,2}[-/]\d{1,2})|(?:ل|لل|ع)?(?P<name>" + _NAMES + r"))"
    r"(?: (?:الجاي|الجايه|القادم|المقبل))?(?!\w)")
_PERIOD_AM = ("الصبح", "صباحا", "صباح", "am")
_PERIOD_PM = ("بعد الظهر", "العصر", "المسا", "مساء", "مسا", "بالليل", "pm")
_PERIOD = "|".join(_PERIOD_AM + _PERIOD_PM)
_TIME = re.compile(
    r"(?<!\w)(?:(?:علي |ع |ل)?(?:الساعه|ساعه|at) )?(?P<hour>\d{1,2})(?::(?P<minute>\d{2}))?"
    r"(?: ?(?P<period>" + _PERIOD + r"))?(?!\w)")


def _date_of(match, today: datetime.date):
    if match["iso"]:
        try:
            return datetime.date(*map(int, re.split("[-/]", match["iso"])))
        except ValueError:
            return None
    name = match["name"]
    if name in _RELATIVE:
        return today + datetime.timedelta(days=_RELATIVE[name])
    delta = (_WEEKDAYS[name] - today.weekday()) % 7
    if delta == 0 and re.search("الجاي|القادم|المقبل|next", match.group()):
        delta = 7
    return today + datetime.timedelta(days=delta)


def split_when(text: str, today: datetime.date):
    """Replaces one date with @d and one clock time with @t. Returns (skeleton, date, (hour, minute, period))."""
    date = clock = None
    found = list(_DATE.finditer(text))
    if len(found) > 1:
        return None
    if found:
        date = _date_of(found[0], today)
        if date is None:
            return None
        text = text[:found[0].start()] + "@d" + text[found[0].end():]
    times = [m for m in _TIME.finditer(text)
             if m["minute"] or m["period"] or re.search(r"(?:الساعه|ساعه|at) $", text[:m.start("hour")])]
    if len(times) > 1:
        return None
    if times:
        m = times[0]
        hour, minute = int(m["hour"]), int(m["minute"] or 0)
        if hour > 23 or minute > 59:
            return None
        period = "am" if m["period"] in _PERIOD_AM else "pm" if m["period"] in _PERIOD_PM else None
        if period and not 1 <= hour <= 12:
            return None
        clock = (hour, minute, period)
        text = text[:m.start()] + "@t" + text[m.end():]
    return " ".join(text.split()), date, clock


def resolve_time(clock, free: list[str] | None):
    """The one HH:mm this can mean. With no am/pm, only published free times may decide it."""
    hour, minute, period = clock
    if period:
        return [f"{hour % 12 + (12 if period == 'pm' else 0):02d}:{minute:02d}"]
    options = [f"{hour:02d}:{minute:02d}"]
    if 1 <= hour <= 11:
        options.append(f"{hour + 12:02d}:{minute:02d}")
    elif free is None and hour == 12:
        options = ["12:00" if not minute else f"12:{minute:02d}"]
    return [o for o in options if free is None or o in free]


# ------------------------------------------------------------------ intents
_BOOKING = r"(?:ال|لل)?(?:حجز|حجزي|موعد|موعدي|زياره|زيارتي)|(?:(?:my|the) )?(?:booking|appointment|visit)"
_IT = r"ه|ها|it"
_CANCEL = r"الغ|الغي|الغيلي|الغيه|الغاء|كنسل|كنسلي|كنسللي|اعمل cancel|اعملي cancel|cancel"
_MOVE = r"غير|غيرلي|اغير|تغيير|اجل|اجلي|اجليلي|انقل|انقلي|بدل|بدللي|خلي|خليلي|reschedule|move|change"
_SHOW = r"(?:(?:ورجيني|وريني|اعرض|اعرضلي|افتح|افتحلي|طلعلي|طلع|وين|هات|show|show me|open) )?"
_QR = (r"(?:ال )?(?:qr|كيو ار)(?: code)?(?: (?:تبع الزياره|تبعي|للزياره))?|(?:ال)?باركود(?: تبع الزياره)?|تذكرتي|تذكره الزياره|"
       r"رمز الزياره|my (?:qr(?: code)?|ticket|pass|visit pass)")
_CITIES = (r"عمان|اربد|الزرقاء|العقبه|السلط|مادبا|الكرك|جرش|عجلون|المفرق|معان|الطفيله|"
           r"amman|irbid|zarqa|aqaba|salt|madaba|karak|jerash|ajloun|mafraq|maan|tafilah")
_ON = r"(?:شغل|شغلي|فعل|فعلي|enable|turn on)"
_OFF = r"(?:طفي|اطفي|سكر|الغي|وقف|عطل|disable|turn off)"
_OPEN = r"(?:انقلني|وديني|خذني|خدني|افتح|افتحلي|انتقل|رجعني|روح|navigate to|open|go to)"
_PAGES = {
    "الحجوزات": "my_bookings", "حجوزاتي": "my_bookings", "صفحه الحجوزات": "my_bookings", "my bookings": "my_bookings",
    "الرئيسيه": "home", "الصفحه الرئيسيه": "home", "home": "home", "the home page": "home",
    "الاشعارات": "notifications", "صفحه الاشعارات": "notifications",
    "ملفي الشخصي": "profile", "الملف الشخصي": "profile", "ال profile": "profile", "my profile": "profile",
    "الاعدادات": "account_settings", "صفحه الاعدادات": "account_settings", "settings": "account_settings",
    "اعدادات الوصول": "accessibility_preferences", "صفحه الدعم": "help_support", "الدعم": "help_support",
    "المفضله": "favorites", "الوظائف": "recruitment", "التوظيف": "recruitment", "الخريطه": "map",
}


def _selected(choice):
    return router._selected(choice)


# ------------------------------------------------------------------ word-level requests about the user's own visits
# A verb plus the thing it applies to, with every other word accounted for. One unknown word means the model decides.
_CANCEL_WORD = re.compile(r"(?:ت|ن)?(?:الغ|الغي|لغي|لغ)(?:لي)?(?:ه|ها)?|(?:ب|ل)?الغاء|ت?كنسل(?:ي|ل)?(?:لي)?(?:ه|ها)?|cancel")
_MOVE_WORD = re.compile(r"(?:ت|ن|ا)?(?:اجل|جل|نقل|غير|بدل)(?:ي|لي)?(?:ه|ها)?|(?:ب|ل)?(?:تاجيل|تغيير|تبديل)|reschedule|move|push|postpone|change")
_VISIT_WORD = re.compile(r"(?:ال|لل|بال|ل)?(?:حجز|موعد|زياره)(?:ي)?|(?:ال|ل)?زيارتي|booking|appointment|visit|reservation")
_VISITS_WORD = re.compile(r"(?:ال)?(?:حجوزات|مواعيد|زيارات)(?:ي)?|bookings|appointments|visits")
_CHANGE_FILLER = set(("بدي اريد ارغب حابب حاب حابه ممكن لو سمحت من فضلك رجاء خلص انا ان اود هاد هاي هذا هاض تبعي تبعتي تاعي لي ياه اياه "
                      "الي علي ل يوم ليوم can we you i d like to want would please the my this that it could need for on").split())
_LIST_FILLER = set(("شو هي ال اللي عندي في الي جاي جايه الجاي الجايه القادمه القادم قادمه ورجيني وريني اعرض اعرضلي ممكن حاجز حاجزه "
                    "حاجزها حاجزهم حاجزتها حاجزتهم حجزتها حجزتهم do have any coming up upcoming i my are the show me next").split())
_OWN = {"حجوزاتي", "مواعيدي", "زياراتي", "عندي", "حاجز", "حاجزه", "حاجزها", "حاجزهم", "حاجزتها", "حاجزتهم", "حجزتها", "حجزتهم", "my", "i"}
# Why they are cancelling, said before the request itself; its "not" does not negate the request.
_REASON = re.compile(r"^(?:خلص )?(?:(?:ما|مش) (?:عاد )?بدي|بطلت بدي|بطل بدي|ما عدت بدي) (?:ال)?(?:حجز|موعد|زياره)(?:ي)? |"
                     r"^(?:انا )?(?:مش|ما) رح (?:اقدر|بقدر) (?:اجي|احضر) |^i (?:can t|cannot|won t be able to) (?:make it|come) (?:so )?")
_QUEUE = re.compile(r"(?:متي|ايمتي|ايمتا) (?:بصير )?دوري|(?:قديش|كم) (?:ضايل|باقي|ضل) (?:ل|علي |ع )?دوري|"
                    r"(?:how long (?:until|till|before)|when is) (?:it )?my turn")
_NEXT_VISIT = re.compile(r"(?:متي|ايمتي|ايمتا) (?:موعدي|زيارتي|حجزي)|when is my (?:next )?(?:appointment|visit|booking)")
_NEARBY = re.compile(r"(?:(?:وين|شو|ورجيني|وريني|دلني علي|دلني ع) )?اقرب (?:فرع|مكان|اشي)(?: (?:الي|علي|عليي|مني|لموقعي|لي|لعندي|عندي))?|"
                     r"(?:(?:anything|something|any branch|what is|what s) )?(?:close|near|nearby) (?:to )?me|"
                     r"(?:what is |what s )?the (?:nearest|closest) (?:branch|place)(?: to me)?")


def _own_visits(t, today, choice, offer, language):
    selected = _selected(choice)
    if _QUEUE.fullmatch(t):
        return offer("track_visit", **selected)
    if _NEXT_VISIT.fullmatch(t):
        return offer("list_my_bookings", which="upcoming")
    parsed = split_when(_REASON.sub("", t), today)
    if parsed is None:
        return None
    skeleton, date, clock = parsed
    words = skeleton.split()
    if not words or len(words) > 12 or _NEGATION & set(words):
        return None
    if not date and not clock and any(_VISITS_WORD.fullmatch(w) for w in words) and _OWN & set(words) \
            and all(w in _LIST_FILLER or _VISITS_WORD.fullmatch(w) for w in words):
        return offer("list_my_bookings")
    cancel = [w for w in words if _CANCEL_WORD.fullmatch(w)]
    move = [w for w in words if _MOVE_WORD.fullmatch(w)]
    if bool(cancel) == bool(move):
        return None
    known = _CHANGE_FILLER | set(cancel) | set(move) | {"@d", "@t"}
    if not all(w in known or _VISIT_WORD.fullmatch(w) for w in words):
        return None
    # Something must say what to change: the booking, or "it" attached to the verb.
    if not (any(_VISIT_WORD.fullmatch(w) for w in words) or "it" in words or any(w.endswith(("ه", "ها")) for w in cancel + move)):
        return None
    if cancel:
        return None if date or clock else offer("cancel_booking", **selected)
    if date is None:
        if clock or not offer("reschedule_booking"):
            return None
        return _say("لأي يوم بدك تنقل الموعد؟", "Which day should I move the appointment to?", language)
    arguments = {"date": date.isoformat()}
    if clock:
        times = resolve_time(clock, None)
        if len(times) != 1 or clock[2] is None and 1 <= clock[0] <= 11:
            return _say("الساعة الصبح ولا المسا؟", "Is that morning or evening?", language)
        arguments["time"] = times[0]
    return offer("reschedule_booking", **selected, **arguments)


# Spoken hours, only used while a list of free times is on screen.
_HOUR_WORDS = {"الواحده": 1, "التنتين": 2, "التلاته": 3, "الثلاثه": 3, "الاربعه": 4, "الخمسه": 5, "السته": 6, "السبعه": 7,
               "الثمانيه": 8, "التمانيه": 8, "التسعه": 9, "العشره": 10, "الحدعش": 11, "الاحدعش": 11, "الطنعش": 12}
_SPOKEN_TIME = re.compile(r"(?<!\w)(?:ع الساعه|علي الساعه|الساعه|عال|علي|ع) (?P<hour>" + "|".join(_HOUR_WORDS) +
                          r")(?: (?P<part>ونص|و نص|وربع|و ربع))?(?!\w)")
# Words that can surround a chosen time ("ok 10:30 is good"). Anything else means it was not simply a choice.
_SLOT_WORDS = set(("خلص خلينا خلي خليه خليها اوكي ok okay تمام طيب ماشي ع علي عال منيح منيحه مناسب مناسبه كويس كويسه بناسبني "
                   "بتناسبني احجز احجزلي بدي اختار let s do works work is good fine great for me at take book make it").split())


def _spoken_hours(text):
    def digits(match):
        part = match["part"] or ""
        minutes = "30" if "نص" in part else "15" if "ربع" in part else "00"
        return f"الساعه {_HOUR_WORDS[match['hour']]}:{minutes}"
    return _SPOKEN_TIME.sub(digits, text)


# ------------------------------------------------------------------ the change that is waiting on the confirmation card
_YES = {"اه", "ايوا", "نعم", "اكد", "اكيد", "تمام", "ماشي", "موافق", "yes", "ok", "okay", "confirm", "yes please"}
_DISCARD = {"لا", "لا خلص", "خلص لا", "بلاش", "لا شكرا", "مش هلا", "no", "never mind", "cancel that", "no thanks"}
_CORRECTION = set(("لا مش بل قصدي انا بدي اقصد خليها خليه خلي اجعلها حطها غيرها بدلها بدل منها يوم ليوم علي ع الساعه ساعه طيب "
                   "الاحسن احسن الموعد no not actually sorry i meant make it change to on at instead rather use the day").split())
_ASSIST_CHANGE = {"مع مساعده": True, "مع مساعد": True, "مع مرافق": True, "with assistance": True,
                  "بدون مساعده": False, "بدون مساعد": False, "بدون مرافق": False, "without assistance": False}


def correction(text: str, allowed: set, language: str, choice, now: datetime.datetime):
    """What the words mean for the proposed change on screen, or None when they are about something else.
    A corrected proposal is a new tool call, so it ends in a new confirmation card: nothing is ever executed here."""
    if not isinstance(choice, dict) or choice.get("type") != "proposal" or choice.get("tool") not in allowed:
        return None
    tool, arguments = choice["tool"], dict(choice.get("arguments") or {})
    said = Sentence(text).text
    plain = router.normalize(text)
    again = _call(tool, **arguments)
    if plain in _DISCARD:
        return _say("تمام، ما تغيّر إشي.", "Okay, nothing was changed.", language)
    if plain in {"الغيه", "الغيها", "كنسله", "كنسلها", "cancel it"}:
        # After a proposed cancellation this agrees with it; after anything else it throws the proposal away.
        return again if tool == "cancel_booking" else _say("تمام، ما تغيّر إشي.", "Okay, nothing was changed.", language)
    if plain in _YES:
        return again  # shows the card again; only its button confirms
    if tool == "cancel_booking":
        return None
    for phrase in sorted(_ASSIST_CHANGE, key=len, reverse=True):
        if re.search(rf"(?<!\w){phrase}(?!\w)", said):
            if tool != "create_booking":
                return None
            arguments["needs_assistant"] = _ASSIST_CHANGE[phrase]
            said = " ".join(re.sub(rf"(?<!\w){phrase}(?!\w)", " ", said).split())
            break
    # "Sunday, not Thursday" / "بدل الخميس": the day being dropped is not the new one.
    said = re.sub(r"(?<!\w)(?:مش|بدل ما|بدل|not|instead of) (?:يوم )?(?:" + _NAMES + r")(?!\w)", " ", said)
    parsed = split_when(_spoken_hours(" ".join(said.split())), now.date())
    if parsed is None:
        return None
    skeleton, date, clock = parsed
    if not all(word in _CORRECTION or word in ("@d", "@t") for word in skeleton.split()):
        return None
    if date is None and clock is None and arguments == (choice.get("arguments") or {}):
        return None
    if date:
        arguments["date"] = date.isoformat()
    if clock:
        times = resolve_time(clock, None)
        if len(times) != 1 or clock[2] is None and 1 <= clock[0] <= 11:
            return _say("الساعة الصبح ولا المسا؟", "Is that morning or evening?", language)
        arguments["time"] = times[0]
    return _call(tool, **arguments)


def resolve(text: str, allowed: set, language: str, role: str | None, choice, now: datetime.datetime):
    """A plan dict, or None when the model should decide."""
    if re.search(r"[?؟].+\S", text or "") or len(text or "") > 160:
        return None
    sentence = Sentence(text)
    t = sentence.text
    if not t or len(t.split()) > 14:
        return None

    def offer(name, **arguments):
        return _call(name, **arguments) if name in allowed else None

    if role == "User":
        result = _own_visits(t, now.date(), choice, offer, language)
        if result is not None:
            return result
    if _NEGATION & set(t.split()) - ({"ما"} if t.startswith(("ما هي", "ما الخدمات")) else set()):
        return None
    if _NEARBY.fullmatch(t):
        return offer("nearby_places")

    # Fixed sentences that only differed by a filler word.
    if t != router.normalize(text):
        again = router.route(t, allowed, language, role, choice, (now.date() + datetime.timedelta(days=1)).isoformat())
        if again is not None:
            return again

    # "The second one, cancel it" points at the visits listed on screen.
    if role == "User" and "cancel_booking" in allowed and isinstance(choice, dict) and choice.get("type") == "bookings":
        if m := _CANCEL_LISTED.fullmatch(t):
            items = choice.get("items") or []
            index = _LISTED[m["a"] or m["b"]]
            if index >= len(items):
                return _say("هالخيار مش موجود بالقائمة الحالية. أي حجز بتقصد؟",
                            "That option is not in the current list. Which visit do you mean?", language)
            return _call("cancel_booking", booking=items[index])

    spoken = _spoken_hours(t) if isinstance(choice, dict) and choice.get("type") == "slots" else t
    parsed = split_when(spoken, now.date())
    if parsed is None:
        return None
    skeleton, date, clock = parsed
    day = date.isoformat() if date else None

    if role == "User":
        result = (_follow_up(skeleton, day, clock, choice, offer, language)
                  or _booking_change(sentence, skeleton, day, clock, choice, offer, language, t)
                  or _new_booking(sentence, day, clock, offer, now))
        if result is not None:
            return result
    if date or clock:
        return None
    return _general(sentence, t, role, choice, offer, language)


def _follow_up(skeleton, day, clock, choice, offer, language):
    if not isinstance(choice, dict):
        return None
    kind = choice.get("type")
    if kind == "draft":
        return _draft(skeleton, choice, offer)
    ordinal = re.fullmatch(r"(?:(?:افتح|افتحلي|ورجيني|وريني|اختار|open|show|show me|pick) )?(?:ال|the )?"
                           r"(?P<n>اول|اولي|تاني|ثاني|تانيه|ثانيه|تالت|ثالث|رابع|خامس|first|second|third|fourth|fifth)(?: one)?", skeleton)
    if ordinal and kind in {"bookings", "slots"}:
        index = {"اول": 0, "اولي": 0, "first": 0, "تاني": 1, "ثاني": 1, "تانيه": 1, "ثانيه": 1, "second": 1,
                 "تالت": 2, "ثالث": 2, "third": 2, "رابع": 3, "fourth": 3, "خامس": 4, "fifth": 4}[ordinal["n"]]
        items = choice.get("items") or []
        if index >= len(items):
            return _say("هالخيار مش موجود بالقائمة الحالية. أي خيار بتقصد؟",
                        "That option is not in the current list. Which one do you mean?", language)
        words = {0: "الاول", 1: "الثاني", 2: "الثالث"}
        if index in words:
            return router.route(words[index], {c for c in _TOOL_NAMES if offer(c)}, language, "User", choice)
        return offer("track_visit", booking=items[index])
    if kind != "slots":
        return None
    free = [s for s in choice.get("items") or [] if isinstance(s, str)]
    words = skeleton.split()
    if clock and words.count("@t") == 1 and all(w == "@t" or w in _SLOT_WORDS for w in words):
        times = resolve_time(clock, free)
        times = [x for x in times if x in free]
        if not times:
            return _say("هالوقت مش من المواعيد المتاحة. اختار من الأوقات المعروضة.",
                        "That time is not one of the free slots. Pick one of the times shown.", language)
        if len(times) > 1:
            return _say("الصبح ولا المسا؟", "Morning or evening?", language)
        arguments = {"date": choice.get("date"), "time": times[0]}
        picked = None
        if choice.get("booking"):
            picked = offer("reschedule_booking", booking=choice["booking"], **arguments)
        elif isinstance(choice.get("assistant"), bool) and choice.get("branch") and choice.get("service"):
            picked = offer("create_booking", branch=choice["branch"], service=choice["service"],
                           needs_assistant=choice["assistant"], **arguments)
        return {**picked, "slot_verified": True} if picked else None
    return None


_LISTED = {"الاول": 0, "first": 0, "التاني": 1, "الثاني": 1, "second": 1, "التالت": 2, "الثالث": 2, "third": 2,
           "الرابع": 3, "fourth": 3, "الخامس": 4, "fifth": 4}
_WHICH = "|".join(_LISTED)
_CANCEL_LISTED = re.compile(rf"(?:ال|the )?(?P<a>{_WHICH})(?: one)? (?:الغيه|الغيها|كنسله|كنسلها|cancel it)|"
                            rf"(?:الغي|الغيلي|كنسل|cancel) (?:the )?(?P<b>{_WHICH})(?: one)?(?: من فضلك| لو سمحت| please)?")
_TOOL_NAMES = ("track_visit", "show_qr_pass", "cancel_booking", "reschedule_booking", "indoor_guidance", "create_booking")
_ASSIST = {"مع مساعده": True, "مع مساعد": True, "مع مرافق": True, "بدي مساعده": True, "اه مع مساعده": True, "with assistance": True,
           "بدون مساعده": False, "بدون مساعد": False, "بدون مرافق": False, "لا بدون مساعده": False, "without assistance": False}


def _draft(skeleton, choice, offer):
    """A booking step the server could not finish; the answer fills exactly the missing part."""
    arguments = dict(choice.get("arguments") or {})
    tool = choice.get("tool")
    if tool not in {"check_availability", "create_booking"}:
        return None
    if choice.get("missing") == "assistance" and skeleton in _ASSIST:
        return offer(tool, **arguments, needs_assistant=_ASSIST[skeleton])
    if choice.get("missing") == "service":
        services = [s for s in choice.get("services") or [] if isinstance(s, dict) and s.get("id") and s.get("name")]
        words = {"الاول": 0, "الاولي": 0, "first": 0, "التاني": 1, "الثاني": 1, "second": 1, "التالت": 2, "الثالث": 2, "third": 2}
        if skeleton in words and words[skeleton] < len(services):
            match = [services[words[skeleton]]]
        else:
            match = [s for s in services if router.normalize(s["name"]) == skeleton]
        if len(match) == 1:
            arguments["service"] = match[0]["id"]
            return offer(tool, **arguments)
    return None


def _booking_change(sentence, skeleton, day, clock, choice, offer, language, t):
    selected = _selected(choice)
    # Cancel: the object may be "the booking", a pronoun, a reference, or "<place>".
    reference = re.fullmatch(rf"(?:{_CANCEL}) (?:{_BOOKING}) (?:رقم |number )?(?P<ref>wus [0-9a-f]{{8,}})", t)
    if reference:
        return offer("cancel_booking", booking=reference["ref"].replace("wus ", "WUS-").upper())
    named = (re.fullmatch(rf"(?:{_CANCEL}) (?:{_BOOKING}) (?:تبع|في|بفرع|عند|at|with|in) (?P<name>.+)", t)
             or re.fullmatch(r"cancel (?:my|the) (?P<name>(?!next\b)[a-z]+(?: [a-z]+)?) (?:booking|appointment|visit)", t))
    if named and day is None and clock is None:
        return offer("cancel_booking", booking=sentence.named(named, "name"))
    if re.fullmatch(rf"(?:{_CANCEL}) (?:{_BOOKING})", t):
        return offer("cancel_booking", **selected)
    if re.fullmatch(r"(?:الغيه|الغيها|كنسله|كنسلها|cancel it)", t):
        return offer("cancel_booking", **selected)
    if re.fullmatch(r"(?:(?:ورجيني|وريني|اعرض|افتح|show) )?(?:ال )?qr تبعه", t):
        return offer("show_qr_pass", **selected)
    # Move: a date is required; without one, ask for it.
    attached = r"(?:غيره|غيرها|اجله|اجلها|انقله|انقلها|بدله|بدلها|خليه|خليها)"
    move = rf"(?:(?:{_MOVE}) (?:(?:{_BOOKING})|{_IT})|{attached})(?: (?:to|الي|ل))?"
    if re.fullmatch(rf"{move} @d(?: @t)?", skeleton):
        arguments = {"date": day}
        if clock:
            times = resolve_time(clock, None)
            if len(times) != 1 or clock[2] is None and 1 <= clock[0] <= 11:
                return _say("الساعة الصبح ولا المسا؟", "Is that morning or evening?", language)
            arguments["time"] = times[0]
        if choice and choice.get("type") == "slots" and choice.get("booking"):
            selected = {"booking": choice["booking"]}
        return offer("reschedule_booking", **selected, **arguments)
    if re.fullmatch(rf"(?:{_MOVE}) (?:{_BOOKING})", skeleton) and offer("reschedule_booking"):
        return _say("لأي يوم بدك تنقل الموعد؟", "Which day should I move the appointment to?", language)
    if re.fullmatch(r"(?:موعد|حجز موعد|احجزلي|احجز لي|book(?: an)? appointment)", skeleton) and offer("create_booking"):
        return _say("لأي فرع وخدمة بدك الموعد؟", "Which branch and service is the appointment for?", language)
    return None


def _new_booking(sentence, day, clock, offer, now):
    """"<book|show times> <branch> <date> [time] [with|without assistance]" in any order after the verb."""
    t = sentence.text
    verb = re.match(r"(?:(?P<book>احجزلي|احجز لي|احجز|book me|book)|(?P<times>شوفلي|ورجيني|اعرضلي|show|check) (?:ال)?(?:مواعيد|اوقات|times|appointments)) ", t)
    if not verb or day is None:
        return None
    if re.search(r"(?<!\w)(?:و|and) ?(?:الغ|احجز|غير|cancel|book|شوف)", t) or "اقرب" in t or "nearest" in t:
        return None
    rest = t[verb.end():]
    assistance = None
    for phrase in sorted(_ASSIST, key=len, reverse=True):
        if re.search(rf"(?<!\w){phrase}(?!\w)", rest):
            assistance = _ASSIST[phrase]
            rest = re.sub(rf"(?<!\w){phrase}(?!\w)", " ", rest)
            break
    date = _DATE.search(rest)
    if date:
        rest = rest[:date.start()] + " " + rest[date.end():]
    time = _TIME.search(rest) if clock else None
    if time:
        rest = rest[:time.start()] + " " + rest[time.end():]
    rest = " ".join(rest.split())
    rest = re.sub(r"^(?:موعد |زياره )?(?:(?:بفرع|في فرع|ب|في|عند|at the|at) ?)?", "", rest)
    rest = re.sub(r"(?: branch)$", "", rest).strip()
    # A second day or a leftover time word means the sentence was not fully understood.
    if re.search(rf"(?<!\w)(?:و|ل|لل|ع)?(?:{_NAMES}|{_PERIOD})(?!\w)|\d|(?<!\w)(?:يوم|الساعه)(?!\w)", rest):
        return None
    if not rest or len(rest.split()) > 5 or rest in {"موعد", "زياره", "an appointment", "a visit"}:
        return None
    # Recover the user's own spelling of the branch words.
    wanted = rest.split()
    spelled = []
    for word, norm in sentence.pairs:
        if wanted and (norm == wanted[0] or norm == "ب" + wanted[0]):
            spelled.append(word[1:] if norm != wanted[0] else word)
            wanted.pop(0)
    branch = " ".join(spelled) if not wanted else rest
    arguments = {"branch": branch, "date": day}
    if assistance is not None:
        arguments["needs_assistant"] = assistance
    if verb["times"] or not clock:
        return offer("check_availability", **arguments)
    times = resolve_time(clock, None)
    if len(times) != 1 or clock[2] is None and 1 <= clock[0] <= 11:
        return None  # morning or evening is the user's to say
    return offer("create_booking", **arguments, time=times[0])


def _general(sentence, t, role, choice, offer, language):
    if re.fullmatch(rf"{_SHOW}(?:{_QR})", t) and role == "User":
        return offer("show_qr_pass", **_selected(choice))
    if re.fullmatch(r"(?:وديني|خدني|خذني|دلني|روح بي)?(?: )?(?:ع|علي|عل|الي)? ?اقرب (?:فرع|مكان)(?: (?:الي|علي|عليي|مني))?", t) \
            or re.fullmatch(r"(?:احجز|احجزلي|احجز لي) (?:ب|في )اقرب (?:فرع|مكان)|find (?:the )?(?:nearest|closest) (?:branch|place)", t) \
            or re.fullmatch(r"find اقرب (?:فرع|مكان)", t):
        return offer("nearby_places")

    # Display options. Only the option the user named is sent.
    if re.fullmatch(rf"{_ON} (?:ال ?)?(?:تباين(?: العالي)?|high contrast)", t):
        return offer("set_accessibility", contrast=True)
    if re.fullmatch(rf"{_OFF} (?:ال ?)?(?:تباين(?: العالي)?|high contrast)", t):
        return offer("set_accessibility", contrast=False)
    if re.fullmatch(rf"(?:{_ON} )?(?:تقليل الحركه|reduce motion)|(?:وقف|قلل|خفف) (?:ال)?(?:حركه|حركات)", t):
        return offer("set_accessibility", reduce_motion=True)
    if re.fullmatch(r"(?:كبر|كبرلي|كبر لي|make the text bigger|increase the font size|increase font size|make text bigger)(?: (?:ال ?)?(?:خط|font|حجم الخط))?(?P<much> كتير| اكتر| much)?", t) \
            and re.search("خط|font|text", t):
        return offer("set_text_size", size="xlarge" if re.search("كتير|اكتر|much", t) else "large")
    if re.fullmatch(r"(?:كبر حجم الخط)", t):
        return offer("set_text_size", size="large")
    theme = re.fullmatch(r"(?:(?:شغل|شغلي|فعل|حول|حوللي|رجعلي|رجع|خلي|switch to|enable|turn on) )?(?:الموقع )?(?:ال ?)?"
                         r"(?P<mode>dark mode|light mode|وضع الداكن|وضع الفاتح|وضع داكن|وضع الليلي)", t)
    if theme:
        return offer("set_theme", mode="light" if re.search("light|الفاتح", theme["mode"]) else "dark")
    tongue = re.fullmatch(r"(?:حول|حولني|حوللي|غير|خلي|switch|change)(?: (?:اللغه|الموقع|the language))?(?: (?:ع|علي|الي|ل|to))?(?: ال)? ?"
                          r"(?P<lang>انجليزي|الانجليزي|الانجليزيه|للانجليزيه|english|عربي|العربي|العربيه|arabic)", t)
    if tongue:
        return offer("set_language", language="en" if re.search("انجليز|english", tongue["lang"]) else "ar")

    if role == "User":
        if re.fullmatch(r"(?:وين وصل|شو صار ب|شو وضع) ?(?:طلب )?(?:الشغل|الوظيفه|التوظيف)|what happened to my (?:job )?application", t):
            return offer("list_my_applications")
        if re.fullmatch(r"(?:عندي (?:اشي )?(?:حجز|حجوزات|موعد|مواعيد))|what (?:appointments|bookings) do i have", t):
            return offer("list_my_bookings")
        if re.fullmatch(r"where am i in the (?:queue|line)", t):
            return offer("track_visit", **_selected(choice))
    page = re.fullmatch(rf"{_OPEN} (?:(?:عل|علي|ع|الي) )?(?P<page>.+)", t)
    if page and role == "User" and page["page"] in _PAGES:
        return offer("open_page", page=_PAGES[page["page"]])

    city = re.fullmatch(rf"(?:(?:شو|ورجيني|وريني|اعرض|اعرضلي|دورلي علي|show|find) )?(?:في )?(?:ال)?(?:خدمات|فروع|اماكن|services|branches|places)"
                        rf"(?: (?:المتاحه|الموجوده|available))? (?:ب|في |in )(?P<city>{_CITIES})", t)
    if city:
        return offer("search_places", city=sentence.named(city, "city").removeprefix("ب"))
    search = re.fullmatch(r"(?:دورلي علي|دور علي|ابحث عن|لاقيلي|search for|look for) (?P<name>(?!اقرب)\S+(?: \S+){0,2})", t)
    if search:
        return offer("search_places", query=sentence.named(search, "name"))
    hours = (re.fullmatch(r"(?:ما هي |شو )?(?:ساعات (?:دوام|عمل)|دوام|اوقات دوام) (?:فرع )(?P<name>.+)", t)
             or re.fullmatch(r"(?:what are the )?opening hours (?:of|for) (?:the )?(?P<name>.+?)(?: branch)?(?: in (?P<city>.+))?", t))
    if hours:
        name = sentence.named(hours, "name")
        if hours.groupdict().get("city"):
            name += " " + sentence.named(hours, "city")
        return offer("branch_details", branch=name)
    services = (re.fullmatch(r"(?:ما |شو )?(?:ال)?خدمات (?:التي يقدمها |اللي بقدمها |تبع )?(?:فرع )(?P<name>.+)", t)
                or re.fullmatch(r"what services (?:does|do) (?:the )?(?P<name>.+?)(?: branch)? (?:offer|provide|have)", t))
    if services:
        return offer("list_services", branch=sentence.named(services, "name"))
    return None
