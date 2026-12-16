"""A booking that is spoken over several turns, resolved against what was really shown.

"بدي أحجز هاي الفترة" means nothing alone. It means something when the last thing on screen was one service of one
branch: then the branch and the service are known, and only the day and the hour are missing. This module keeps that
booking as a `pending booking` memory line and fills it, one answer at a time, until the existing tools can run.

Rules that never bend:
* an id comes only from a line the site itself wrote to the memory (a service or branch it had shown), never from the
  model and never from a guess; when the words could mean several things, ask which one;
* nothing is booked here: the end of this path is `check_availability` or `create_booking`, and the second one only
  ever produces a confirmation card that the person confirms;
* a sentence that is about something else is left alone (None), so the rest of the assistant decides;
* a choice that other choices depend on invalidates them: a new service drops the time (free times belong to a service),
  a new branch drops the service (a service belongs to a branch); an entity of a branch that is no longer in focus is
  stale and is not reused.

The memory lines are written by the site (AssistantController); this module only reads them and asks the site to
add `pending booking ...` / `previous booking ...` lines through the "memory" key of its answer. `previous` is the booking
that was replaced or proposed last, so "go back" and "the same service next week" have something real to point at.
"""
from __future__ import annotations

import datetime
import re

import router
import understand

GUID = r"[0-9a-fA-F-]{36}"
_SERVICE_LINE = re.compile(rf'^service "(?P<name>[^"\n]*)" id=(?P<id>{GUID}) at branch "(?P<bname>[^"\n]*)" id=(?P<bid>{GUID})\s*$')
_BRANCH_LINE = re.compile(rf'^branch "(?P<bname>[^"\n]*)" id=(?P<bid>{GUID}) services: (?P<list>.*)$')
_SERVICE_ITEM = re.compile(rf'"(?P<name>[^"\n]*)" id=(?P<id>{GUID})')
_BOOKING = re.compile(rf"^(?P<kind>pending|previous) booking (?:none|branch=(?P<b>{GUID})(?: service=(?P<s>{GUID}))?(?: date=(?P<d>\d{{4}}-\d\d-\d\d))?"
                      r"(?: time=(?P<t>\d\d:\d\d))?(?: ask=(?P<ask>ampm))?(?: assist=(?P<a>yes|no))?(?: (?P<earliest>earliest))?)\s*$")
_FOCUS = re.compile(rf'^focus branch "[^"\n]*" id=(?P<id>{GUID})\s*$')
BLOCKING_CHOICES = {"slots", "draft", "proposal"}  # the existing follow-up logic owns the next plain words


def read(memory) -> dict:
    """What the site's memory lines say: services on screen (in order), the branches shown with them, the branch in focus,
    the pending booking and the previous one."""
    services, branches, grouped, focus, pending, previous = [], [], None, None, None, None
    needs_branch = False
    for line in (memory if isinstance(memory, str) else "").splitlines():
        line = line.strip()
        if m := _BRANCH_LINE.match(line):
            items = [{"id": s["id"], "name": s["name"], "bid": m["bid"], "bname": m["bname"]} for s in _SERVICE_ITEM.finditer(m["list"])]
            branches = branches + [{"id": m["bid"], "name": m["bname"]}] if grouped == "branch" else [{"id": m["bid"], "name": m["bname"]}]
            services = services + items if grouped == "branch" else items
            grouped = "branch"
        elif m := _SERVICE_LINE.match(line):
            item = {"id": m["id"], "name": m["name"], "bid": m["bid"], "bname": m["bname"]}
            services = services + [item] if grouped == "service" else [item]
            branches = []
            grouped = "service"
        else:
            grouped = None
            if m := _FOCUS.match(line):
                focus = m["id"]
            elif line.startswith("focus "):
                focus = None
            elif line == "pending booking earliest":
                pending, needs_branch = None, True
            elif m := _BOOKING.match(line):
                value = ({"branch": m["b"], "service": m["s"], "date": m["d"], "time": m["t"], "ask": m["ask"], "earliest": bool(m["earliest"]),
                                                                                                "assist": None if m["a"] is None else m["a"] == "yes"} if m["b"] else None)
                if m["kind"] == "pending":
                    pending = value
                    needs_branch = False
                else:
                    previous = value
    # A booking that points at a branch other than the one now in focus belongs to a conversation that moved on.
    if pending and focus and pending["branch"] != focus:
        pending = None
    if needs_branch and focus:
        shown = [service["id"] for service in services if service["bid"] == focus]
        pending = {"branch": focus, "service": shown[0] if len(shown) == 1 else None, "earliest": True}
    return {"services": services, "branches": branches, "focus": focus, "pending": pending, "previous": previous}


def booking_line(kind: str, p) -> str:
    if not p:
        return f"{kind} booking none"
    return (f"{kind} booking branch={p['branch']}" + (f" service={p['service']}" if p.get("service") else "") + (f" date={p['date']}" if p.get("date") else "")
            + (f" time={p['time']}" if p.get("time") else "") + (" ask=ampm" if p.get("ask") else "")
            + ("" if p.get("assist") is None else f" assist={'yes' if p['assist'] else 'no'}") + (" earliest" if p.get("earliest") else ""))


def pending_line(p) -> str:
    return booking_line("pending", p)


# ------------------------------------------------------------------ the words
_BOOK = re.compile(r"^(?:(?:يا وصول|لو سمحت|طيب|طب|ممكن|بدي|حابب|اريد|بحب|بدنا|وبعدين) )*(?:احجز(?:لي| لي| لنا)?|حجز|book(?: me)?|make a booking for)(?: |$)")
_ORDINAL = {"اول": 0, "اولي": 0, "اوله": 0, "الاول": 0, "الاولي": 0, "first": 0, "تاني": 1, "ثاني": 1, "تانيه": 1, "ثانيه": 1, "الثاني": 1, "التاني": 1,
            "الثانيه": 1, "التانيه": 1, "second": 1, "تالت": 2, "ثالث": 2, "تالته": 2, "ثالثه": 2, "الثالث": 2, "التالت": 2, "الثالثه": 2,
            "التالته": 2, "third": 2, "رابع": 3, "الرابع": 3, "رابعه": 3, "الرابعه": 3, "fourth": 3, "خامس": 4, "الخامس": 4, "خامسه": 4, "الخامسه": 4, "fifth": 4}
_THIS = {"هاي", "هاد", "هاض", "هذا", "هذه", "هادي", "هيدي", "هاظ", "this", "it", "that", "ايها", "اياها", "اياه", "ايه"}
_NOUNS = {"الفتره", "فتره", "الخدمه", "خدمه", "الموعد", "موعد", "الوقت", "وقت", "الاشي", "اشي", "one", "slot", "service", "الفتره"}
_FILLER = {"ب", "في", "علي", "ع", "الساعه", "ساعه", "لي", "لنا", "ال", "الي", "ل", "ليوم", "يوم", "at", "on", "for", "the", "a", "me", "please",
           "لو", "سمحت", "من", "فضلك", "خدمه", "الخدمه", "رقم", "number", "no"}
_AMPM_AM = {"الصبح", "صباحا", "صباح", "صبح", "am"}
_AMPM_PM = {"المسا", "مساء", "مسا", "العصر", "بعد الظهر", "بالليل", "pm"}
_STOP = {"لا", "خلص", "بلاش", "لا خلص", "خلص لا", "الغي", "الغيه", "الغيها", "no", "cancel", "never mind", "cancel that", "forget it", "لا شكرا"}
_CHANGE = r"^(?:(?:لا )?(?:بدي )?)?(?:غير|غيرلي|بدل|بدللي|change)(?: ?ال)?(?: ?(?:{}))$"
_CHANGE_DAY = re.compile(_CHANGE.format("يوم|تاريخ|day|date"))
_CHANGE_TIME = re.compile(_CHANGE.format("وقت|ساعه|time|hour"))
_CHANGE_SERVICE = re.compile(_CHANGE.format("خدمه|service"))
_CHANGE_BRANCH = re.compile(_CHANGE.format("فرع|branch"))
# "No, I want the other branch" / "the same appointment but at another branch" / "the second branch".
_OTHER_BRANCH = re.compile(r"(?<!\w)(?:(?:ب|ل)?(?P<definite>ال)?فرع|branch)(?: ?(?P<which>(?:ال)?(?:اول|ثاني|تاني|ثالث|تالت|رابع)[ةهي]?|اخر|ثانيه|تانيه|different|other|another|second|first|third))(?!\w)")
_PICK = re.compile(r"^(?:لا )?(?:اختار|اختر|ختار|خلي|خليني|خليها|choose|pick|select|take)(?:لي| لي)? (?P<rest>.+)$")
_SAME_AS_BEFORE = re.compile(r"(?<!\w)نفس (?:ال)?(?:خدمه|حجز|موعد|اشي|طلب)(?!\w)|(?<!\w)same (?:service|booking|one)(?!\w)")
_NEXT_WEEK = re.compile(r"(?<!\w)(?:ال)?اسبوع (?:ال)?(?:جاي|جايه|قادم|جاى)(?!\w)|(?<!\w)next week(?!\w)")
_SAME_APPOINTMENT = re.compile(r"(?<!\w)نفس (?:ال)?(?:موعد|وقت|ساعه)(?!\w)|(?<!\w)same (?:time|appointment)(?!\w)")
_GO_BACK = re.compile(r"^(?:لا )?(?:ارجع|رجع|رجعني|رجعلي|go back|back|undo)(?: (?P<tail>.*))?$")
_GO_BACK_TAIL = {"للي", "اللي", "الي", "قبل", "السابق", "سابق", "السابقه", "للطلب", "للحجز", "الطلب", "الحجز", "ال", "الى", "ع", "ل", "previous", "before",
                 "to", "the", "last", "one", "request", "booking", "للخدمه", "للاولي", "للاول", "لل"}
# "No, don't cancel everything, just ...": the request goes on; what follows is the correction.
_KEEP_GOING = re.compile(r"^(?:لا )?(?:تلغي|تلغيها|تلغيه|الغي|بلاش تلغي|don't cancel|do not cancel|dont cancel)(?: (?:كل ?شي|الكل|الحجز|الطلب|everything|it|all))? ?(?:،|,)? ?(?:بس|لكن|بل|just|only|but)\s+")
_CORRECTION_WORDS = understand._CORRECTION | {"بكرا", "اليوم", "الموعد", "ال", "اكيد", "تمام", "ماشي"}


_ASSIST_PHRASE = re.compile(r"(?<!\w)(?:(?:اه |ايوه |لا )?(?:ما )?(?:مع|بدون|من غير|بدي|بدنا) (?:مساعده|مساعد|مرافق|موظف)(?: شخص| موظف)?|with(?:out)? (?:staff )?(?:assistance|help)|no assistance)(?!\w)")


def _split_assist(t: str):
    """"with assistance" / "without assistance" anywhere in a sentence: (True | False | None, the sentence without it). It is never assumed."""
    m = _ASSIST_PHRASE.search(t)
    if not m:
        return None, t
    phrase = m.group(0)
    without = bool(re.search(r"بدون|من غير|ما بدي|ما بدنا|without|no assistance|^لا ", phrase))
    return (not without), " ".join((t[:m.start()] + " " + t[m.end():]).split())


_MONTHS = {"يناير": 1, "كانون الثاني": 1, "كانون التاني": 1, "فبراير": 2, "شباط": 2, "مارس": 3, "اذار": 3, "ابريل": 4, "نيسان": 4, "مايو": 5, "ايار": 5,
           "يونيو": 6, "حزيران": 6, "يوليو": 7, "تموز": 7, "اغسطس": 8, "اب": 8, "سبتمبر": 9, "ايلول": 9, "اكتوبر": 10, "تشرين الاول": 10,
           "نوفمبر": 11, "تشرين الثاني": 11, "تشرين التاني": 11, "ديسمبر": 12, "كانون الاول": 12}
_MONTH_NAMES = "|".join(sorted(map(re.escape, _MONTHS), key=len, reverse=True))
_DAY_MONTH = re.compile(rf"(?<![\d:])(?P<d>\d{{1,2}}) (?:من |ب|شهر )?(?P<m>{_MONTH_NAMES})(?: (?P<y>\d{{4}}))?(?!\w)")
_ISO = re.compile(r"(?<!\d)(?P<y>\d{4}) (?P<m>\d{1,2}) (?P<d>\d{1,2})(?!\d)")
_AFTER = re.compile(r"(?<!\w)بعد (?:(?P<n>\d{1,2}) (?:ايام|يوم)|(?P<two>يومين)|(?P<one>يوم)|(?P<w>اسبوع)|(?P<ww>اسبوعين))(?!\w)")


def _own_date(t: str, today: datetime.date):
    """Dates the shared parser does not know: "14 ديسمبر", "2026-12-14" (as speech-to-text writes it), "after two days"."""
    try:
        if m := _DAY_MONTH.search(t):
            year = int(m["y"]) if m["y"] else today.year
            found = datetime.date(year, _MONTHS[m["m"]], int(m["d"]))
            if not m["y"] and found < today:
                found = found.replace(year=year + 1)
            return found, (t[:m.start()] + " " + t[m.end():])
        if m := _ISO.search(t):
            return datetime.date(int(m["y"]), int(m["m"]), int(m["d"])), (t[:m.start()] + " " + t[m.end():])
        if m := _AFTER.search(t):
            days = int(m["n"]) if m["n"] else 2 if m["two"] else 1 if m["one"] else 7 if m["w"] else 14
            return today + datetime.timedelta(days=days), (t[:m.start()] + " " + t[m.end():])
    except ValueError:
        return None, t  # "31 شباط": not a day
    return None, t


def _when(text: str, today: datetime.date):
    """understand.split_when plus the spoken dates it does not know. Same result shape: (skeleton, date, clock)."""
    found, rest = _own_date(text, today)
    parsed = understand.split_when(" ".join(rest.split()), today)
    if found is None or parsed is None:
        return parsed if found is None else ((" ".join(rest.split()), found, None) if parsed is None else None)
    skeleton, date, clock = parsed
    return skeleton, date or found, clock


def _say(ar, en, language, memory=None):
    out = {"reply": ar if language == "ar" else en, "tool_calls": []}
    if memory:
        out["memory"] = memory
    return out


def _names(services, language):
    shown = [s["name"] for s in services[:3]]
    return "، ".join(shown) if language == "ar" else ", ".join(shown)


def _match_named(tokens: list[str], services, many: bool = False):
    """The one service whose words contain every remaining word, or None. Leading ب/ل/ال are the spelling of speech.
    With many=True: every service that matches (so a name shared by two branches can be told apart from a name that matches none)."""
    wanted = [re.sub(r"^(?:بال|لل|ال|ب|ل)(?=\w{3,})", "", w) for w in tokens]
    found = []
    for s in services:
        words = {re.sub(r"^(?:ال)", "", w) for w in router.normalize(s["name"]).split()}
        if wanted and all(w in words for w in wanted):
            found.append(s)
    if many:
        return found
    return found[0] if len(found) == 1 else None


def _with_history(result, old, new, previous):
    """Adds the booking lines to an answer. The booking being replaced becomes `previous`, so one step back is always possible."""
    if result is None:
        return None
    result["memory"] = [pending_line(new)] + ([booking_line("previous", old)] if old and old != new else [])
    return result


def _which_service(pending, services, offered, language):
    """A booking that still has no service: show what is known, or fetch the branch's services."""
    shown = [s for s in services if s["bid"] == pending["branch"]]
    if shown:
        return _say(f"أي خدمة بالضبط؟ مثلاً: {_names(shown, language)}. احكي رقمها أو اسمها.",
                    f"Which service exactly? For example: {_names(shown, language)}. Say its number or name.", language)
    if "list_services" in offered:
        return {"reply": "", "tool_calls": [{"name": "list_services", "arguments": {"branch": pending["branch"]}}]}
    return _say("أي خدمة بدك؟", "Which service do you want?", language)


def _finish(pending, today, language, offered, services=()):
    """Asks for what is still missing, or hands the complete booking to a tool."""
    if not pending.get("service"):
        asked = _which_service(pending, list(services), offered, language)
        return asked
    earliest = pending.get("earliest") and not pending.get("date") and not pending.get("time")
    if not pending.get("date") and not earliest:
        return _say("تمام. لأي يوم بدك الموعد؟", "Okay. Which day do you want?", language)
    if pending.get("assist") is None:
        return _say("بدك تحجز مع مساعدة موظف بالفرع، ولا بدون مساعدة؟", "Do you need staff assistance for the visit, or not?", language)
    if earliest:
        if "create_booking" not in offered:
            return None
        return {"reply": "", "tool_calls": [{"name": "create_booking", "arguments": {
            "branch": pending["branch"], "service": pending["service"], "needs_assistant": pending["assist"], "earliest": True}}]}
    if pending.get("ask") == "ampm":
        return _say("الساعة الصبح ولا المسا؟", "Is that morning or evening?", language)
    base = {"branch": pending["branch"], "service": pending["service"], "date": pending["date"], "needs_assistant": pending["assist"]}
    if not pending.get("time"):
        if "check_availability" not in offered:
            return None
        return {"reply": "", "tool_calls": [{"name": "check_availability", "arguments": base}]}
    if "create_booking" not in offered:
        return None
    # The card this produces is the confirmation; the pending booking has done its job either way.
    return {"reply": "", "tool_calls": [{"name": "create_booking", "arguments": {**base, "time": pending["time"]}}], "_done": True}


def _conclude(result, old, new, previous):
    """Finalizes an answer: a finished booking becomes `previous` (and nothing is pending any more)."""
    if result is None:
        return None
    if result.pop("_done", False):
        result["memory"] = [pending_line(None), booking_line("previous", new)]
        return result
    return _with_history(result, old, new, previous)


def _clock(started, clock):
    times = understand.resolve_time(clock, None)
    started["time"], started["ask"] = times[0], (None if len(times) == 1 else "ampm")


def _other_branches(state, base_branch):
    return [b for b in state["branches"] if b["id"] != base_branch]


def _branch_switch(t, state, base, offered, language):
    """"The other branch", "the second branch", "the same appointment at another branch". Returns (target_branch_id | answer)."""
    m = _OTHER_BRANCH.search(t)
    branches = state["branches"]
    if not branches and not base:
        return None, None  # nothing to switch between: the rest of the assistant decides
    if not branches:
        return None, _say("ما عندي فرع ثاني معروض. احكيلي اسم الفرع اللي بدك ياه.", "I have no other branch on screen. Tell me the branch name.", language)
    word = (m["which"] or "") if m else ""
    index = _ORDINAL.get(re.sub(r"^ال", "", word)) if m and m["definite"] else None
    if index is None and m and m["definite"]:
        index = _ORDINAL.get(word)
    if index is not None:
        if index >= len(branches):
            return None, _say("هالفرع مش موجود بالقائمة الحالية. أي فرع بتقصد؟", "That branch is not in the list. Which branch do you mean?", language)
        return branches[index]["id"], None
    others = _other_branches(state, base.get("branch") if base else None)
    if len(others) == 1:
        return others[0]["id"], None
    if not others:
        return None, _say("هاد الفرع الوحيد المعروض. احكيلي اسم الفرع اللي بدك ياه.", "This is the only branch shown. Tell me the branch name you want.", language)
    names = "، ".join(b["name"] for b in others[:3])
    return None, _say(f"أي فرع بدك؟ مثلاً: {names}.", f"Which branch? For example: {names}.", language)


def _command(t, state, today, offered, language):
    """The explicit context commands. Returns an answer, or None when `t` is not one of them."""
    pending, previous = state["pending"], state["previous"]
    base = pending or previous
    revived = False
    # "No, don't cancel everything, just change the time": the request lives on, even if it was just proposed.
    if m := _KEEP_GOING.match(t):
        t = t[m.end():].strip()
        if not pending and previous:
            pending, revived = dict(previous), True
        if not pending:
            return None
        if _CHANGE_TIME.fullmatch(t):
            new = {**pending, "time": None, "ask": None}
            return _conclude(_finish(new, today, language, offered, state["services"]), previous if revived else pending, new, previous)
        if _CHANGE_DAY.fullmatch(t):
            new = {**pending, "date": None, "time": None, "ask": None}
            return _conclude(_finish(new, today, language, offered, state["services"]), pending, new, previous)
        if _CHANGE_SERVICE.fullmatch(t) or _CHANGE_BRANCH.fullmatch(t) or _OTHER_BRANCH.search(t):
            return _command(t, {**state, "pending": pending}, today, offered, language)
        return None

    # go back one step
    if m := _GO_BACK.match(t):
        tail = (m["tail"] or "").split()
        if all(w in _GO_BACK_TAIL for w in tail):
            if not previous:
                return _say("ما في طلب سابق أرجعلو.", "There is no earlier request to go back to.", language) if pending or state["services"] else None
            new = dict(previous)
            result = _finish(new, today, language, offered, state["services"])
            if result is None:
                return None
            lines = [pending_line(new)] + ([booking_line("previous", pending)] if pending else [])
            if result.pop("_done", False):
                lines = [pending_line(None), booking_line("previous", new)]
            result["memory"] = lines
            return result
        return None

    # the same service, a week later
    if _SAME_AS_BEFORE.search(t) and _NEXT_WEEK.search(t):
        if not base or not base.get("service"):
            return _say("أي خدمة بالضبط؟ احكيلي اسمها أو افتحها من الشاشة.", "Which service exactly? Tell me its name.", language)
        start = datetime.date.fromisoformat(base["date"]) if base.get("date") else today
        start = max(start, today)
        new = {"branch": base["branch"], "service": base["service"], "date": (start + datetime.timedelta(days=7)).isoformat(), "time": None, "ask": None,
               "assist": base.get("assist")}
        return _conclude(_finish(new, today, language, offered, state["services"]), pending, new, previous)

    # another branch (the second, "the other one"), possibly keeping the day and the hour
    keep_slot = bool(_SAME_APPOINTMENT.search(t))
    wants_branch = bool(_CHANGE_BRANCH.fullmatch(t)) or (_OTHER_BRANCH.search(t) and re.match(r"^(?:لا |no )?(?:بدي|بدنا|خلي|نفس|احجز|حجز|غير|want|same|book|change)", t))
    if wants_branch:
        target, answer = _branch_switch(t, state, base, offered, language)
        if answer is not None:
            return answer
        if target is None:
            return None
        new = {"branch": target, "service": None, "date": (base or {}).get("date"), "time": (base or {}).get("time") if keep_slot else None,
               "ask": None if not keep_slot else (base or {}).get("ask"), "assist": (base or {}).get("assist")}
        # A service belongs to a branch: the old one is dropped, and the new branch's services are fetched for the person to choose from.
        if "list_services" in offered:
            return {"reply": "", "tool_calls": [{"name": "list_services", "arguments": {"branch": target}}],
                    "memory": [pending_line(new)] + ([booking_line("previous", base)] if base else [])}
        return None

    # change the service: the free times of the old one mean nothing for the new one
    if _CHANGE_SERVICE.fullmatch(t):
        if not base:
            return None
        new = {**base, "service": None, "time": None, "ask": None}
        result = _finish(new, today, language, offered, state["services"])
        return _conclude(result, pending or base, new, previous)

    # pick from what is on screen: "choose the first one"
    if m := _PICK.match(t):
        tokens = [w for w in m["rest"].split() if w not in _FILLER and w not in _NOUNS]
        ordinal = next((_ORDINAL[w] for w in tokens if w in _ORDINAL), None)
        rest = [w for w in tokens if w not in _ORDINAL and w not in _THIS]
        services = state["services"]
        chosen = None
        if ordinal is not None and not rest:
            if ordinal >= len(services):
                return _say("هالخيار مش موجود بالقائمة الحالية. أي خدمة بتقصد؟", "That option is not in the list. Which service do you mean?", language)
            chosen = services[ordinal]
        elif rest and ordinal is None:
            chosen = _match_named(rest, services)
        elif len(services) == 1 and any(w in _THIS for w in tokens) and not rest:
            chosen = services[0]
        if chosen is None:
            return None
        old = pending
        new = {**(pending or {}), "branch": chosen["bid"], "service": chosen["id"]}
        if not pending or pending.get("service") != chosen["id"]:
            new["time"], new["ask"] = None, None
        new.setdefault("date", None)
        new.setdefault("time", None)
        new.setdefault("ask", None)
        new.setdefault("assist", None)
        return _conclude(_finish(new, today, language, offered, services), old, new, previous)
    return None


def check_day(memory, choice, day: datetime.date, language, offered):
    """Check a calendar day without carrying over a time from the previous appointment."""
    state = read(memory)
    pending = state["pending"]
    if not pending and isinstance(choice, dict) and choice.get("type") == "slots" and not choice.get("booking"):
        if choice.get("branch") and choice.get("service"):
            pending = {"branch": choice["branch"], "service": choice["service"], "assist": choice.get("assistant")}
    if not pending:
        return _say(f"لأي خدمة بدك أفحص المواعيد يوم {day:%Y-%m-%d}؟",
                    f"Which service should I check for {day:%Y-%m-%d}?", language)
    updated = {**pending, "date": day.isoformat(), "time": None, "ask": None, "earliest": False}
    return _conclude(_finish(updated, day, language, offered, state["services"]), state["pending"], updated, state["previous"])


def plan(said: str, memory, offered: set, language: str, now: datetime.datetime, choice=None):
    """A plan dict (reply or tool calls, plus "memory" lines to add), or None when this is not a spoken booking in progress."""
    if not said or not ({"check_availability", "create_booking"} & offered):
        return None
    if re.search(r"[?؟]", said) or len(said) > 120:
        return None
    state = read(memory)
    today = now.date()
    t = router.normalize(said)

    assist, request = _split_assist(t)
    if re.fullmatch(r"(?:(?:بدي )?(?:احجز(?:لي| لي)?|حجز) )?(?:ب?اقرب (?:وقت|موعد)(?: ممكن| متاح)?|اول موعد متاح)|"
                    r"(?:book(?: me)? )?(?:(?:the )?(?:earliest|soonest)(?: available)? (?:appointment|time|slot)|as soon as possible)", request):
        pending = state["pending"]
        if not pending and isinstance(choice, dict) and choice.get("type") in {"slots", "draft"} and not choice.get("booking"):
            pending = {"branch": choice.get("branch"), "service": choice.get("service"), "assist": choice.get("assistant")}
        if not pending and state["focus"]:
            services = [service for service in state["services"] if service["bid"] == state["focus"]]
            pending = {"branch": state["focus"], "service": services[0]["id"] if len(services) == 1 else None}
        if not pending or not pending.get("branch"):
            return _say("لأي فرع بدك أفحص أقرب موعد؟", "Which branch should I check for the earliest appointment?", language,
                        ["pending booking earliest"])
        updated = {**pending, "date": None, "time": None, "ask": None, "earliest": True}
        if assist is not None:
            updated["assist"] = assist
        return _conclude(_finish(updated, today, language, offered, state["services"]), state["pending"], updated, state["previous"])

    # -- explicit commands: they act even while a card is outstanding, because they say what they mean ----------------
    commanded = _command(t, state, today, offered, language)
    if commanded is not None:
        return commanded
    if isinstance(choice, dict) and choice.get("type") in BLOCKING_CHOICES:
        if not (state["pending"] or {}).get("earliest"):
            return None  # the existing follow-up logic owns the next plain words ("tomorrow", "the second time")
    pending = state["pending"]

    # -- a pending booking is being filled in -----------------------------------------------------------------------
    if pending:
        said_assist, remainder = _split_assist(t)
        if said_assist is not None:
            pending = {**pending, "assist": said_assist}
            if not remainder or remainder in {"بدي", "بدنا", "اريد", "i want", "please"}:
                return _conclude(_finish(pending, today, language, offered, state["services"]), state["pending"], pending, state["previous"])
            t = remainder
        if t in _STOP:
            return _with_history(_say("تمام، لغيت طلب الحجز.", "Okay, I dropped the booking request.", language), pending, None, state["previous"])
        # no service yet: the answer may be which one
        if not pending.get("service"):
            tokens = [w for w in t.split() if w not in _FILLER and w not in _NOUNS]
            ordinal = next((_ORDINAL[w] for w in tokens if w in _ORDINAL), None)
            rest = [w for w in tokens if w not in _ORDINAL and w not in _THIS]
            shown = [s for s in state["services"] if s["bid"] == pending["branch"]]
            chosen = None
            if ordinal is not None and not rest and ordinal < len(shown):
                chosen = shown[ordinal]
            elif rest and ordinal is None and tokens:
                chosen = _match_named(rest, shown)
            elif len(shown) == 1 and tokens and all(w in _THIS for w in tokens):
                chosen = shown[0]
            if chosen is not None:
                new = {**pending, "service": chosen["id"], "time": pending.get("time"), "ask": pending.get("ask")}
                return _conclude(_finish(new, today, language, offered, state["services"]), pending, new, state["previous"])
        if t in _AMPM_AM | _AMPM_PM and pending.get("ask") == "ampm" and pending.get("time"):
            hour, minute = map(int, pending["time"].split(":"))
            hour = hour % 12 + (12 if t in _AMPM_PM else 0)
            new = {**pending, "time": f"{hour:02d}:{minute:02d}", "ask": None}
            return _conclude(_finish(new, today, language, offered, state["services"]), pending, new, state["previous"])
        if _CHANGE_DAY.fullmatch(t):
            new = {**pending, "date": None}
            return _conclude(_say("لأي يوم بدك الموعد؟", "Which day do you want?", language), pending, new, state["previous"])
        if _CHANGE_TIME.fullmatch(t):
            new = {**pending, "time": None, "ask": None}
            if not pending.get("date"):
                return _conclude(_say("لأي يوم بدك الموعد؟", "Which day do you want?", language), pending, new, state["previous"])
            return _conclude(_finish(new, today, language, offered, state["services"]), pending, new, state["previous"])
        # "Sunday, not tomorrow": the day being dropped is not the new one.
        kept = re.sub(r"(?<!\w)(?:مش|بدل ما|بدل|not|instead of) (?:يوم )?(?:" + understand._NAMES + r")(?!\w)", " ", t)
        parsed = _when(understand._spoken_hours(" ".join(kept.split())), today)
        if parsed is not None:
            skeleton, date, clock = parsed
            words = [w for w in skeleton.split() if w not in ("@d", "@t")]
            if (date or clock) and all(w in _CORRECTION_WORDS or w in _FILLER or w in _AMPM_AM | _AMPM_PM for w in words):
                updated = dict(pending)
                if date:
                    updated["date"] = date.isoformat()
                    updated["earliest"] = False
                if clock:
                    _clock(updated, clock)
                return _conclude(_finish(updated, today, language, offered, state["services"]), pending, updated, state["previous"])

    # -- a new booking that points at something on screen ----------------------------------------------------------
    said_assist, t = _split_assist(t)
    m = _BOOK.match(t)
    if not m:
        return None
    parsed = _when(understand._spoken_hours(t[m.end():].strip()), today)
    if parsed is None:
        return None
    skeleton, date, clock = parsed
    tokens = [w for w in skeleton.split() if w not in ("@d", "@t")]
    ordinal = next((_ORDINAL[w] for w in tokens if w in _ORDINAL), None)
    points = ordinal is not None or any(w in _THIS for w in tokens)
    tokens = [w for w in tokens if w not in _ORDINAL and w not in _THIS and w not in _NOUNS and w not in _FILLER]
    services = state["services"]
    target = None
    if tokens:
        target = _match_named(tokens, services)
        if target is None:
            same = _match_named(tokens, services, many=True)
            if len(same) > 1:  # one name, several branches: the person says which, by the number in the list
                where = "، ".join(sorted({s["bname"] for s in same})[:3])
                return _say(f"هالخدمة موجودة بأكثر من فرع: {where}. احكي رقمها من القائمة أو اسم الفرع.",
                            f"That service is offered at more than one branch: {where}. Say its number in the list, or the branch name.", language)
            return None  # a word that is no service on screen: not this path's business ("بدي أحجز إنترنت")
    elif not points:
        if not pending or not pending.get("service"):
            return None
        target = {"id": pending["service"], "bid": pending["branch"]}
    started = {"branch": None, "service": None, "date": date.isoformat() if date else None, "time": None, "ask": None, "assist": said_assist}
    if clock:
        _clock(started, clock)
    if target is None:
        if ordinal is not None:
            if ordinal >= len(services):
                return _say("هالخيار مش موجود بالقائمة الحالية. أي خدمة بتقصد؟", "That option is not in the list. Which service do you mean?", language)
            target = services[ordinal]
        elif len(services) == 1:
            target = services[0]
        elif pending and pending.get("service") and not services:
            target = {"id": pending["service"], "bid": pending["branch"]}
        elif len(services) > 1:
            # Which one is for the person to say, but the day and the hour already said are not lost, and the branch is known if the list is one branch's.
            branch_ids = {s["bid"] for s in services}
            result = _say(f"أي خدمة بالضبط؟ مثلاً: {_names(services, language)}. احكي رقمها أو اسمها.",
                          f"Which service exactly? For example: {_names(services, language)}. Say its number or name.", language)
            if len(branch_ids) == 1:
                started["branch"] = next(iter(branch_ids))
                return _with_history(result, pending, started, state["previous"])
            return result
        elif state["focus"] and "list_services" in offered:
            return {"reply": "", "tool_calls": [{"name": "list_services", "arguments": {"branch": state["focus"]}}]}
        else:
            return _say("أي خدمة وأي فرع بدك؟", "Which service and branch do you want?", language)
    started["branch"] = target["bid"] if "bid" in target else target["branch"]
    started["service"] = target["id"]
    return _conclude(_finish(started, today, language, offered, services), pending, started, state["previous"])
