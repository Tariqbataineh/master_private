"""Fast path: common requests are mapped to a tool (or answered) without calling the language model.

Only short, unambiguous sentences match; everything else goes to the model. A route is used only when
the tool is among the tools offered for this account, so the role rules of the site still decide.
"""
import json
import re

_DIACRITICS = re.compile(r"[ً-ٰٟـ]")


def normalize(text: str) -> str:
    text = _DIACRITICS.sub("", (text or "").lower())
    text = re.sub("[أإآ]", "ا", text).replace("ى", "ي").replace("ة", "ه")
    text = re.sub(r"[^\w\s]", " ", text)
    return re.sub(r"\s+", " ", text).strip()


def _has(text: str, *words: str) -> bool:
    return any(w in text for w in words)


GREETINGS = {"مرحبا", "مرحبا كيفك", "اهلا", "اهلين", "هلا", "هلا والله", "السلام عليكم", "صباح الخير", "مساء الخير",
             "hello", "hi", "hey", "good morning", "good evening"}
THANKS = ("شكرا", "يعطيك العافيه", "يسلمو", "thanks", "thank you")
BOOKING_STARTS = {
    "بدي احجز", "بدي احجز موعد", "بدي احجز تذكره", "بدي احجز زياره",
    "حاب احجز موعد", "احجزلي موعد", "احجز لي موعد",
    "book a visit", "book an appointment", "i want to book a visit",
}

SHOW = ("شو", "ورجيني", "اعرض", "عرض", "وريني", "اعطيني", "بدي اشوف", "show", "list", "what")


# Whole-sentence intents (normalized text, full match). Anything looser is left to the model.
_B = r"(?:حجزي|موعدي|زيارتي)"
_SEE = r"(?:(?:شو|وين|ورجيني|وريني|اعرض|اعرضلي|افتح|بدي اشوف) )?"
SAY = {
    "User": [
        (r"(?:بدي )?(?:اغير|غير|بدل|اجل) (?:موعدي|حجزي)", "reschedule_booking",
         "لأي يوم بدك تنقل الموعد؟", "Which day should I move the appointment to?"),
        (r"(?:بدي )?(?:افتح|اقدم) (?:شكوي|طلب دعم)", "create_support_request",
         "شو المشكلة اللي صارت معك؟", "What problem did you run into?"),
    ],
    "": [
        (r"شو بقدر اعمل(?: هون)?|what can i do(?: here)?", None,
         "بتقدر تستكشف الفروع والخدمات والوظائف. شو بدك تلاقي؟",
         "You can explore branches, services and jobs. What are you looking for?"),
    ],
}
TOOLS = {
    "User": [
        (_SEE + r"(?:حجوزاتي|زياراتي|مواعيدي)", "list_my_bookings", {}),
        (_SEE + r"(?:تذكرتي|تذكره الزياره|رمز الزياره|الكيو ار|الباركود)|show my (?:qr|ticket|pass)", "show_qr_pass", {}),
        (r"(?:شو علي (?:هسا|اليوم)|شو صار بزيارتي|وين (?:صار )?دوري|رقم دوري|وصل دوري|طلعت|انطلقت|انا بالطريق|on my way)", "track_visit", {}),
        (r"(?:بدي )?(?:الغ|الغي|الغيلي|كنسل|كنسلي) " + _B + r"|الغيها|الغيه|cancel it", "cancel_booking", {}),
        (r"شو صار (?:بشكوتي|بطلبي للدعم)", "list_support_requests", {}),
        (r"شو صار (?:بالوظيفه|بطلب التوظيف)", "list_my_applications", {}),
    ],
    "Organization": [
        (r"شو عندي(?: اليوم)?|what do i have today", "organization_dashboard", {}),
        (r"(?:ارني|ورجيني|اعرض|شو) حجوزات اليوم|حجوزات اليوم|today s bookings", "list_visitor_bookings", {"day": "today"}),
        (r"شو صار بتسجيل المؤسسه", "organization_overview", {}),
        (r"شو (?:خطتي|باقتي|اشتراكي)", "organization_subscription", {}),
        (r"تابع طلب الدعم|شو صار بطلب الدعم", "organization_support", {}),
    ],
    "Admin": [
        (r"مين (?:عدل|غير) السجل", "admin_recent_audit", {}),
        (r"شو عمل المساعد", "admin_assistant_activity", {}),
    ],
}
OPEN = {
    "User": [
        (r"(?:بدي )?(?:اغير|غير) (?:كلمه السر|كلمه المرور)", "account_settings"),
        (r"(?:بدي )?(?:اعدل|عدل) (?:رقمي|ملفي)(?: الشخصي)?|(?:بدي )?(?:ارفع|ارفعلي) (?:السيره|السيره الذاتيه|سيرتي)", "profile"),
        (r"(?:وين )?تقييمي(?: بدي اعدله)?|(?:بدي )?(?:اعدل|عدل) تقييمي|تقييماتي", "my_reviews"),
        (r"(?:بدي )?(?:اقيم|قيم) (?:الزياره|زيارتي)", "write_review"),
        (r"(?:افتح )?(?:احتياجات الوصول|اعدادات الوصول|تفضيلات الوصول)", "accessibility_preferences"),
    ],
    "": [
        (r"كيف (?:احجز|بحجز)|how do i book", "booking_information"),
        (r"(?:بدي )?مكان (?:بلا|بدون) درج", "smart_match"),
        (_SEE + r"(?:حجوزاتي|زياراتي|تذكرتي)|(?:بدي )?(?:الغ|الغي) " + _B, "sign_in"),
    ],
    "Organization": [
        (r"(?:اضف|بدي اضيف|ضيف) فرع", "org_add_branch"),
        (r"(?:غير|عدل) (?:عنوان )?الفرع|تفاصيل (?:ال)?فرع(?: \w+)?", "org_branch_edit"),
        (r"سكر (?:يوم )?الجمعه|(?:عدل|غير) (?:ساعات|دوام) الفرع", "org_branch_hours"),
        (r"(?:اضف|ضيف) مدخل مناسب|ميزات الوصول", "org_branch_access"),
        (r"(?:اضف|ضيف|غير|ارفع) (?:صوره|صور)(?: الفرع)?", "org_branch_photos"),
        (r"(?:ابعث|ارسل) الفرع للمراجعه|شو نتيجه مراجعه الفرع|وافقوا عليه", "org_branch_review"),
        (r"(?:وافق|وافق علي الحجز|انهي الزياره|وصل الزائر)", "org_bookings"),
        (r"شو تقييمات الزوار|تقييمات الزوار", "org_visit_reviews"),
        (r"(?:ابعث|ارسل) (?:امتحان|مقابله|عرض)(?: عمل)?", "org_recruitment"),
        (r"ادفع|(?:بدي )?(?:اضيف|ازيد) (?:فروع|سعه)|زادت السعه", "org_subscription_manage"),
        (r"شو الجديد(?: عندي)?", "org_notifications"),
        (r"(?:عدل )?(?:بيانات|اعدادات) المؤسسه", "org_settings"),
        (r"مين غير الفرع", "org_audit"),
        (r"صفر البيانات", "org_reset"),
    ],
    "Admin": [
        (r"شو (?:اللي )?بده مراجعه", "admin_dashboard"),
        (r"(?:لاقي|دور علي) (?:مؤسسه|حجز)(?: او حجز)?", "admin_search"),
        (r"راجع المؤسسه", "admin_organizations"),
        (r"راجع بيانات الحساب", "admin_account_data"),
        (r"وافق علي الفرع|ارجع الفرع|راجع الفرع", "admin_branches"),
        (r"راجع تذكره", "admin_tickets"),
        (r"راجع حساب(?: مستخدم)?", "admin_users"),
        (r"عدل الصلاحيه|عدل الصلاحيات", "admin_roles"),
        (r"انه(?:ي)? جلسه", "admin_sessions"),
        (r"شو صار بحدث الامان", "admin_security"),
        (r"افتح سياق حساب(?: للمراجعه)?", "admin_impersonation"),
        (r"(?:افتح )?التقارير", "admin_reports"),
        (r"صدر التقرير", "admin_exports"),
        (r"راجع تقييم", "admin_reviews"),
        (r"راجع مرفق", "admin_media"),
        (r"راجع التوصيات", "admin_recommendations"),
        (r"راجع (?:اشتراك|فاتوره)", "admin_subscriptions"),
        (r"راجع (?:وظيفه|امتحان)", "admin_jobs"),
        (r"انشر اعلان", "admin_announcements"),
        (r"جدول صيانه", "admin_maintenance"),
        (r"غير اعداد", "admin_settings"),
        (r"شو وضع النظام", "admin_health"),
        (r"راجع خطا", "admin_errors"),
        (r"استرجع سجل", "admin_recovery"),
    ],
}

ORDINALS = {0: {"الاول", "الاولي", "الخيار الاول", "first", "the first", "the first one"},
            1: {"الثاني", "التاني", "الثانيه", "التانيه", "الخيار الثاني", "second", "the second", "the second one"},
            2: {"الثالث", "التالت", "الخيار الثالث", "third", "the third", "the third one"}}
THIS = {"هاي", "هاد", "this one"}


def _selected(choice) -> dict:
    """The single booking the conversation is about, when the server-signed choice holds exactly one."""
    if isinstance(choice, dict) and choice.get("type") == "bookings" and len(choice.get("items") or []) == 1:
        return {"booking": choice["items"][0]} if isinstance(choice["items"][0], str) and choice["items"][0] else {}
    return {}


def _call(name, **arguments):
    return {"reply": "", "tool_calls": [{"name": name, "arguments": arguments}]}


def _say(ar: str, en: str, language: str):
    return {"reply": ar if language == "ar" else en, "tool_calls": []}


def route(text: str, allowed: set, language: str, role: str | None = None, choice=None, tomorrow=None):
    """Returns a plan dict, or None when the model should decide."""
    t = normalize(text)
    if not t:
        return None
    # Explicit navigation is separate from data reads and booking mutations.
    if role == "User" and "open_page" in allowed:
        nav = re.fullmatch(r"(?:(?:يا وصول|لو سمحت|بدي|اريد ان|اريد|ممكن) )*(?:انقلني|تنقلني|وديني|خذني|افتح|انتقل|رجعني|navigate|open|go to) (?:(?:عل|علي|ع|الى|الي|to) )?(?:صفحه |the page |page )?(.+)", t)
        if nav:
            destinations = {
                "الحجوزات":"my_bookings", "حجوزاتي":"my_bookings", "زياراتي":"my_bookings", "my bookings":"my_bookings",
                "الرئيسيه":"home", "الصفحه الرئيسيه":"home", "للصفحه الرئيسيه":"home", "للرئيسيه":"home", "home":"home", "الاشعارات":"notifications", "notifications":"notifications",
                "حسابي":"account_settings", "ملفي الشخصي":"profile", "my profile":"profile", "اعدادات حسابي":"account_settings",
                "الاعدادات":"account_settings", "settings":"account_settings", "اعدادات الوصول":"accessibility_preferences",
                "الوظائف":"recruitment", "التوظيف":"recruitment", "jobs":"recruitment", "recruitment":"recruitment",
                "الخدمات":"services", "services":"services", "المؤسسات":"organizations", "الفروع":"organizations", "organizations":"organizations",
                "الخريطه":"map", "map":"map", "التذاكر":"my_tickets", "تذاكري":"my_tickets", "my tickets":"my_tickets",
                "الدعم":"help_support", "المساعده والدعم":"help_support", "support":"help_support", "المفضله":"favorites",
            }
            if nav[1] in destinations:
                return _call("open_page", page=destinations[nav[1]])
    # V3: deterministic commands use exact intent and the offered tool set.
    direct_v3 = intelligence_v3(t, allowed, language, role, choice)
    if direct_v3 is not None:
        return direct_v3
    # Definitions are not requests to mutate a visit. Match complete utterances only.
    if re.fullmatch(r"(?:شو|ايش|ما) الفرق بين الحجز وتسجيل الوصول(?: للفرع)?|what is the difference between booking and check in", t):
        return _say("الحجز يعني تحديد موعد للزيارة، وتسجيل الوصول يعني إثبات إنك وصلت للفرع، مش إن الزيارة انتهت.", "Booking reserves a visit time. Check-in records your arrival at the branch; it does not complete the visit.", language)
    if re.fullmatch(r"(?:شو|ايش|ماذا) يعني تسجيل الوصول(?: للفرع)?|what is check in", t):
        return _say("تسجيل الوصول يعني إثبات إنك وصلت للفرع. بعدها بتتابع حالة الزيارة حسب النظام.", "Check-in records your arrival at the branch. You can then follow the visit status.", language)
    if t in {"كيف بقدر اتابع طلباتي", "كيف اتابع طلباتي", "كيف اتابع طلبي", "how can i track my requests"}:
        if role == "User":
            return _say("قصدك حجوزاتك، طلبات الدعم، ولا طلبات التوظيف؟", "Do you mean bookings, support requests or job applications?", language)
        if role == "Organization":
            return _say("قصدك حجوزات الزوار، طلبات الدعم، ولا طلبات التوظيف؟", "Do you mean visitor bookings, support requests or recruitment?", language)
        if role == "Admin":
            return _say("أي نوع من السجلات بدك تتابع؟", "Which type of records do you want to track?", language)
        if role == "":
            return _call("open_page", page="sign_in") if "open_page" in allowed else _say("سجّل دخول بحسابك عشان تتابع طلباتك.", "Sign in to track your requests.", language)
        return None
    if role == "User":
        direct = user_intent(t, allowed, language, choice, tomorrow)
        if direct is not None:
            return direct
    if len(t.split()) > 8:
        return None
    words = set(t.split())

    if t in GREETINGS:
        return _say("أهلاً فيك! شو بتحب أساعدك فيه؟", "Hello! How can I help you?", language)
    if len(t.split()) <= 4 and _has(t, *THANKS):
        return _say("العفو، أي وقت!", "You're welcome!", language)
    def offer(name, **arguments):
        return _call(name, **arguments) if name in allowed else None

    index = next((i for i, names in ORDINALS.items() if t in names), None)
    if role == "User" and isinstance(choice, dict) and choice.get("type") in {"slots", "bookings"} and (index is not None or t in THIS):
        items = choice.get("items") or []
        if index is None:
            index = 0 if len(items) == 1 else -1
        if not 0 <= index < len(items):
            return _say("هالخيار مش موجود بالقائمة الحالية. أي خيار بتقصد؟", "That option is not in the current list. Which option do you mean?", language)
        if 0 <= index < len(items):
            if choice.get("type") == "slots":
                args = {"date": choice["date"], "time": items[index]}
                if choice.get("booking"):
                    return offer("reschedule_booking", booking=choice["booking"], **args)
                if not isinstance(choice.get("assistant"), bool) or not choice.get("branch") or not choice.get("service"):
                    return _say("حدد نوع المساعدة والفرع والخدمة أولاً.", "Specify assistance, branch and service first.", language)
                return offer("create_booking", branch=choice["branch"], service=choice["service"],
                             needs_assistant=choice["assistant"], **args)
            if choice.get("type") == "bookings":
                tool = choice.get("tool")
                if tool not in {"track_visit", "show_qr_pass", "cancel_booking", "reschedule_booking", "indoor_guidance"} or not isinstance(items[index], str):
                    return None
                return offer(tool, booking=items[index], **{k: v for k, v in (choice.get("arguments") or {}).items() if k in {"arriving", "date", "time", "reason"}})

    if role == "User" and re.fullmatch(r"(?:احفظ|ضيف|شيل|احذف) (?:هالفرع|هاد الفرع)(?: (?:عندي|بالمفضله|من المفضله))?", t):
        if isinstance(choice, dict) and choice.get("type") == "place":
            return offer("save_favorite", branch=choice["items"][0], saved=not t.startswith(("شيل", "احذف")))
        return None

    if t in {"وصلت", "وصل الزائر", "i arrived", "visitor arrived"}:
        if role == "User" and t in {"وصلت", "i arrived"}:
            return offer("track_visit", arriving=True, **_selected(choice))
        if role == "Organization":
            return offer("open_page", page="org_bookings")
        if role == "":
            return offer("open_page", page="sign_in")
    if t in {"شو هسا", "شو علي هسا", "دوري اجا", "what now", "is it my turn"} and role == "User":
        return offer("track_visit", **_selected(choice))
    if t in {"وين تذكرتي", "وين رمز الزياره", "my qr", "where is my ticket"} and role == "User":
        return offer("show_qr_pass", **_selected(choice))
    if role == "User" and tomorrow and t in {"خليه بكرا", "خليها بكرا", "بدلها لبكرا", "اجلها لبكرا", "move it to tomorrow"}:
        return offer("reschedule_booking", date=tomorrow, **_selected(choice))
    if t in {"احجزلي بكرا بعد الظهر", "احجز لي بكرا بعد الظهر", "book me tomorrow afternoon"} | BOOKING_STARTS:
        if "create_booking" in allowed:
            return _say("لأي خدمة بدك تحجز؟", "Which service do you want to book?", language)
        if role == "":
            return offer("open_page", page="sign_in")
    if t in {"الغ حجزي", "الغي حجزي", "cancel my booking"}:
        if role == "":
            return offer("open_page", page="sign_in")
        if role == "User":
            return offer("cancel_booking", **_selected(choice))
    key = role  # None means the caller gave no role: no role table applies
    for pattern, tool, ar, en in SAY.get(key, []):
        if re.fullmatch(pattern, t) and (tool is None or tool in allowed):
            return _say(ar, en, language)
    for pattern, tool, args in TOOLS.get(key, []):
        if re.fullmatch(pattern, t) and tool in allowed:
            selected = _selected(choice) if tool in {"track_visit", "show_qr_pass", "cancel_booking"} else {}
            return _call(tool, **args, **selected)
    for pattern, page in OPEN.get(key, []):
        if re.fullmatch(pattern, t) and "open_page" in allowed:
            return _call("open_page", page=page)
    pages = {
        "بدي اغير كلمه السر": "account_settings", "change my password": "account_settings",
        "عدل رقمي وارفع السيره": "profile", "افتح ملفي الشخصي": "profile",
        "ارني تجارب الناس": "reviews", "افتح تقييمات المجتمع": "reviews",
        "دخلني": "sign_in", "سجلني": "register", "نسيت كلمه السر": "forgot_password",
        "عندي مؤسسه": "org_sign_in", "بدي ادخل لوحه الاداره": "admin_sign_in",
        "افتح فروعنا": "org_branches", 
    }
    if t == "في شغل":
        return offer("list_jobs")
    if t in pages:
        return offer("open_page", page=pages[t])
    if t in {"شو صار بشكواي", "شو صار بطلب الدعم"}:
        return offer("organization_support" if role == "Organization" else "list_support_requests")
    if t in {"شو صار بطلب الشغل", "شو صار بطلب الوظيفه"}:
        return offer("list_my_applications")
    if t in {"شو الجديد عندي", "شو الجديد"} and role == "User":
        return offer("list_notifications")

    # A simple fast path must not discard a negation, a second action, or search filters.
    if words & {"لا", "مش", "ما", "not", "dont", "don", "and"} or re.search(r" و(?:شغل|اطفي|افتح|احجز|الغ)", t):
        return None
    if t in {"شغل التباين", "شغل التباين العالي", "enable high contrast"}:
        return offer("set_accessibility", contrast=True)
    if t in {"اقرب فرع", "وين اقرب فرع", "اقرب مكان", "ارني اقرب مكان", "nearest branch", "nearest place", "closest branch"}:
        return offer("nearby_places")
    if re.fullmatch(_SEE + r"(?:حجوزاتي|مواعيدي|my bookings|my appointments)", t):
        return offer("list_my_bookings")
    if re.fullmatch(_SEE + r"(?:المفضله|مفضلتي|my favorites|my favourites)", t):
        return offer("list_favorites")
    if _has(t, "اشعاراتي", "الاشعارات", "my notifications", "notifications"):
        return offer("list_notifications")
    if _has(t, "طلبات الدعم", "طلبات المساعده", "support requests"):
        if "organization_support" in allowed:
            return offer("organization_support")
        return offer("list_support_requests")
    if _has(t, "طلبات التوظيف", "طلباتي للوظايف", "my applications", "job applications"):
        return offer("list_my_applications")
    if _has(t, "وظايف", "وظائف", "شواغر", "فرص عمل", "job vacancies", "open jobs") and _has(t, *SHOW, "في"):
        return offer("list_jobs")
    if _has(t, "اقرا الصفحه", "اقرالي الصفحه", "read the page", "read this page"):
        return offer("read_page")
    if _has(t, "تراجع", "ارجع كل شي", "undo"):
        return offer("undo_last_change")
    if _has(t, "سجل عملياتي", "تاريخ عملياتي", "my assistant history", "assistant history"):
        return offer("show_assistant_history")
    if _has(t, "لوحه المعلومات", "لوحه التحكم", "dashboard") and "organization_dashboard" in allowed:
        return offer("organization_dashboard")
    if _has(t, "الاشتراك", "الباقه", "subscription"):
        return offer("organization_subscription")
    if _has(t, "سجل التدقيق", "audit log", "audit"):
        return offer("admin_recent_audit")
    if _has(t, "نشاط المساعد", "assistant activity"):
        return offer("admin_assistant_activity")

    if _has(t, "الوضع الليلي", "وضع ليلي", "الوضع الداكن", "وضع داكن", "دارك", "dark mode", "night mode"):
        return offer("set_theme", mode="dark")
    if _has(t, "الوضع الفاتح", "وضع فاتح", "الوضع النهاري", "وضع نهاري", "light mode", "day mode"):
        return offer("set_theme", mode="light")
    if _has(t, "كبر الخط", "كبرلي الخط", "كبر لي الخط", "تكبير الخط", "خط اكبر", "خط كبير", "bigger text", "larger text", "increase text"):
        return offer("set_text_size", size="xlarge" if _has(t, "كتير", "اكتر", "جدا", "much", "very") else "large")
    if _has(t, "صغر الخط", "صغرلي الخط", "تصغير الخط", "الخط العادي", "خط عادي", "normal text", "smaller text"):
        return offer("set_text_size", size="normal")
    if _has(t, "بالانجليزي", "انجليزي", "english") and _has(t, "غير", "حول", "خلي", "switch", "change", "to english"):
        return offer("set_language", language="en")
    if _has(t, "بالعربي", "عربي", "arabic") and _has(t, "غير", "حول", "خلي", "switch", "change", "to arabic"):
        return offer("set_language", language="ar")
    return None


def _result(content: str):
    try:
        data = json.loads(content or "")
    except ValueError:
        return None
    return data if isinstance(data, dict) else None


def grounded_reply(messages: list, language: str, role: str | None = None):
    """After a tool ran: for simple tools build the spoken reply from the real result instead of asking the model."""
    if not messages or messages[-1].get("role") != "tool":
        return None
    name = str(messages[-1].get("tool_name") or messages[-1].get("name") or "")
    data = _result(str(messages[-1].get("content") or ""))
    if not data:
        return None
    ar = language == "ar"
    if data.get("needs_confirmation") is True:
        if isinstance(data.get("reply"), str) and data["reply"].strip():
            return _say(data["reply"], data["reply"], language)
        return _say("راجع التفاصيل وأكّد من الزر.", "Review the details and press Confirm.", language)
    if data.get("needs_location") is True:
        return _say("شارك موقعك عشان أبحث عن الأقرب، أو حدّد المنطقة.", "Share your location to find the nearest branch, or tell me the area.", language)
    # A service-supplied reply, confirmation, or error outranks speculative synthesis.
    if isinstance(data.get("reply"), str) and data["reply"].strip():
        return _say(data["reply"], data["reply"], language)
    if data.get("error") == "appointment_passed" or data.get("reason") == "APPOINTMENT_PASSED":
        return _say("الموعد مضى بتوقيت الأردن. اختار تاريخ ووقت بالمستقبل.", "That appointment has passed in Jordan. Choose a future date and time.", language)
    if data.get("error") in {"invalid_date", "invalid_time"}:
        return _say("حددلي اليوم والساعة بشكل واضح.", "Please specify the date and time clearly.", language)
    if data.get("error") == "missing_branch":
        return _say("أي فرع بتقصد؟", "Which branch do you mean?", language)
    if data.get("error") == "branch_not_found":
        return _say("ما لقيت فرع منشور بهالاسم. شو اسم الفرع أو المنطقة؟", "No published branch matched. What is its name or area?", language)
    if data.get("needs_choice") and data.get("places"):
        return _say("لقيت أكثر من فرع. اختار الفرع اللي بتقصده.", "Several branches matched. Choose the one you mean.", language)
    if data.get("error") == "assistance_required":
        return _say("بدك تحجز مع مساعدة موظف بالفرع، ولا بدون مساعدة؟", "Do you need staff assistance for the visit, or not?", language)
    if "free_times" in data:
        times = data["free_times"]
        if not times and data.get("reason") == "OUTSIDE_HOURS":
            return _say("ما في وقت ضمن دوام الفرع والخدمة بكفي للزيارة بهاليوم. أي يوم ثاني بناسبك؟", "No appointment fits the branch and service hours that day. What other day works for you?", language)
        if not times and data.get("reason") == "HOURS_UNAVAILABLE":
            return _say("ساعات دوام الفرع مش معتمدة أو مش متوفرة، فما بقدر أحجز هسا.", "Approved branch hours are unavailable, so booking is not possible.", language)
        if not times:
            return _say("ما في مواعيد متاحة بهاليوم. أي يوم ثاني بناسبك؟",
                        "There are no appointments that day. What other day works for you?", language)
        shown = "، ".join(times[:2])
        return _say(f"متاح {shown}. أي وقت بناسبك؟", f"Available: {', '.join(times[:2])}. Which time works for you?", language)
    if data.get("ok") is not True:
        if data.get("sign_in_required") or data.get("error") == "sign_in_required":
            return _say("افتح صفحة الدخول بحساب المستخدم.", "Open the user sign-in page.", language)
        if data.get("error") in {"not_permitted", "forbidden", "entitlement_required", "permission_required"}:
            return _say("هالإجراء مش متاح لحسابك.", "This action is unavailable for your account.", language)
        if data.get("error") == "not_found" and name in {"track_visit", "show_qr_pass", "cancel_booking", "reschedule_booking", "indoor_guidance"}:
            return _say("ما لقيت حجز متاح إلك بهالرقم. افتح زياراتي واختار الحجز.", "That booking is unavailable to your account. Open My visits and choose a booking.", language)
        if data.get("needs_choice") and data.get("bookings"):
            return _say("أي زيارة بتقصد؟", "Which visit do you mean?", language)
        if data.get("needs_choice") and "services" in data and not data["services"]:
            return _say("ما في خدمات منشورة قابلة للحجز بهالفرع.", "This branch has no published bookable services.", language)
        if data.get("needs_choice") and data.get("services"):
            return _say("أي خدمة بدك؟", "Which service do you want?", language)
        return _say("ما قدرت أكمل الإجراء هسا. راجع التفاصيل أو جرّب مرة ثانية.", "I could not complete the action. Review the details or try again.", language)
    if sum(1 for m in messages[_last_user(messages) + 1:] if m.get("role") == "tool") > 1:
        return None  # allow successful multi-tool tasks to continue, not failed actions
    if name in ("set_theme", "set_text_size", "set_language", "set_accessibility", "undo_last_change", "highlight_element", "read_page"):
        return _say("رح أطبّق الطلب على الصفحة.", "I’ll apply this on the page.", language)
    if name == "save_favorite":
        branch = data.get("branch")
        return (_say(f"تم حفظ {branch} بالمفضلة.", f"{branch} was added to favorites.", language)
                if data.get("saved") else _say(f"تمت إزالة {branch} من المفضلة.", f"{branch} was removed from favorites.", language))
    if name == "show_qr_pass":
        return _say("هاي تذكرة زيارتك. اعرض الرمز للاستقبال.", "Here’s your visit pass. Show the code at reception.", language)
    if name == "list_notifications" and data.get("latest"):
        return _say(f"عندك {data['total']} إشعارات. آخر واحد: {data['latest'][0]}.",
                    f"You have {data['total']} notifications. Latest: {data['latest'][0]}.", language)
    if name == "list_notifications" and data.get("total") == 0:
        return _say("ما عندك إشعارات حالياً.", "You have no notifications right now.", language)
    if name == "list_favorites" and isinstance(data.get("favorites_total"), int):
        n = data["favorites_total"]
        return _say("ما عندك عناصر محفوظة." if n == 0 else f"عندك {n} عناصر بالمفضلة. شوف البطاقة.", "You have no saved items." if n == 0 else f"You have {n} saved items. See the card.", language)
    count = data.get("count", data.get("total", data.get("shown")))
    if name == "list_my_bookings" and isinstance(count, int):
        if count == 0 and data.get("scope") == "today":
            return _say("ما لقيت حجوزات لليوم.", "No bookings found for today.", language)
        if count == 0:
            return {"reply": "ما عندك حجوزات حالياً." if ar else "You have no bookings right now.", "tool_calls": []}
        if data.get("scope") == "today" and data.get("bookings"):
            return _say(f"هاي حجوزات اليوم: {_num_ar(count)} معروضة مع حالتها.", f"Showing {count} of today’s bookings and their status.", language)
        if data.get("bookings"):
            first = data["bookings"][0]
            return _say(f"عندك {_num_ar(count)} معروضة. أول زيارة لـ{first['branch']} بتاريخ {first['date']} الساعة {first['time']}.",
                        f"You have {count} bookings shown. The first is at {first['branch']} on {first['date']} at {first['time']}.", language)
        return {"reply": f"عندك {_num_ar(count)}، شوف التفاصيل بالبطاقة تحت." if ar else f"You have {count}. The details are on the card below.", "tool_calls": []}
    return _places_reply(name, data, messages, language, role)


# A request that still needs another step (book, check a time, get directions, read details) goes to the model.
_MORE_STEPS = re.compile(r"حجز|موعد|مواعيد|فاضي|وديني|خذني|وصلني|دلني|اتجاه|كيف (?:اروح|بروح|اوصل|بوصل)|تفاصيل|ساعات|دوام|متي|ايمتي|"
                         r"\b(?:book|appointment|slot|reserve|take me|directions|navigate|how do i get|details|hours|open|when)")


def _places_reply(name: str, data: dict, messages: list, language: str, role: str | None):
    """Replies for place and service lookups, built only from fields the server returned."""
    index = _last_user(messages)
    if index < 0:
        return None
    asked = normalize(str(messages[index].get("content") or ""))
    if name == "directions_to_branch" and isinstance(data.get("branch"), str):
        return _say(f"هاي بطاقة الاتجاهات لـ{data['branch']}. اضغط زر فتح الاتجاهات.",
                    f"Here is the directions card for {data['branch']}. Press Open directions.", language)
    if _MORE_STEPS.search(asked):
        return None
    if name in ("search_places", "nearby_places"):
        places = data.get("places")
        if not isinstance(places, list) or not places or not isinstance(places[0], dict):
            return None
        first = places[0]
        organization, branch = str(first.get("organization") or ""), str(first.get("branch") or "")
        # A branch name often already carries the organization's name; saying both repeats it.
        label = branch if organization and organization in branch else " - ".join(x for x in (organization, branch) if x)
        if not label:
            return None
        if name == "nearby_places":
            km = first.get("distance_km")
            far_ar = f"، على بعد {km} كم" if isinstance(km, (int, float)) else ""
            far_en = f", {km} km away" if isinstance(km, (int, float)) else ""
            offer_ar = " بدك تحجز فيه؟" if role == "User" else ""
            offer_en = " Do you want to book there?" if role == "User" else ""
            return _say(f"أقرب فرع هو {label}{far_ar}.{offer_ar}", f"The nearest branch is {label}{far_en}.{offer_en}", language)
        if len(places) == 1:
            return _say(f"لقيت {label}. التفاصيل بالبطاقة.", f"I found {label}. Details are on the card.", language)
        return _say(f"عدد الفروع المعروضة {len(places)}، أولها {label}.", f"Showing {len(places)} branches, starting with {label}.", language)
    if name == "list_services" and isinstance(data.get("services"), list):
        names = [str(x.get("name") if isinstance(x, dict) else x) for x in data["services"] if x]
        at = f" بـ{data['branch']}" if data.get("branch") else ""
        at_en = f" at {data['branch']}" if data.get("branch") else ""
        if not names:
            return _say(f"ما في خدمات منشورة{at}.", f"There are no published services{at_en}.", language)
        more = len(names) > 3
        return _say(f"الخدمات{at}: {'، '.join(names[:3])}{'، والباقي بالبطاقة' if more else ''}.",
                    f"Services{at_en}: {', '.join(names[:3])}{', and more on the card' if more else ''}.", language)
    return None


def _last_user(messages: list) -> int:
    for i in range(len(messages) - 1, -1, -1):
        if messages[i].get("role") == "user":
            return i
    return -1


def _num_ar(n: int) -> str:
    return {1: "حجز واحد", 2: "حجزين"}.get(n, f"{n} حجوزات")


# Exact, read-oriented personal intents. No record IDs are invented here.
_USER_READS = [
    (r"(?:شو|ايش|وين|اعرض|ورجيني|وريني) (?:كل حجوزاتي|كل زياراتي|حجوزاتي السابقه|زياراتي السابقه)|all my bookings", "list_my_bookings", {"which": "all"}),
    (r"(?:شو|وين|ورجيني|اعرض) (?:حجوزاتي القادمه|زياراتي القادمه|مواعيدي القادمه)|upcoming bookings", "list_my_bookings", {"which": "upcoming"}),
    (r"(?:شو|وين|ورجيني|اعرض) (?:طلباتي للتوظيف|طلبات الشغل|طلباتي للوظائف)|my job applications", "list_my_applications", {}),
    (r"(?:شو|وين|ورجيني|اعرض) (?:شكاواي|شكاوي|طلبات الدعم الخاصه فيني)|my support requests", "list_support_requests", {}),
    (r"(?:شو|وين|ورجيني|اعرض) (?:الوظائف المتاحه|الوظايف المتاحه|فرص العمل)|available jobs", "list_jobs", {}),
    (r"(?:شو|وين|ورجيني|اعرض) (?:اشعاراتي الجديده|الاشعارات الجديده)|new notifications", "list_notifications", {}),
    (r"(?:شو|وين|ورجيني|اعرض) (?:الاماكن المحفوظه|الفروع المحفوظه)|saved places", "list_favorites", {}),
]
_USER_PAGES = [
    (r"افتح (?:حسابي|اعدادات حسابي)|open account settings", "account_settings"),
    (r"افتح (?:ملفي|ملفي الشخصي)|open my profile", "profile"),
    (r"افتح (?:تذاكري|صفحه التذاكر)|open my tickets", "my_tickets"),
    (r"افتح (?:الدعم|المساعده|صفحه الدعم)|open support", "help_support"),
    (r"افتح (?:طلب دعم|صفحه الشكوي)|open support form", "support_request"),
    (r"افتح (?:الوظائف|التوظيف|طلبات التوظيف)|open recruitment", "recruitment"),
    (r"(?:متي امتحاني|متي مقابلتي|افتح امتحاني|شو نتيجه امتحاني|وصلني عرض عمل)|open my exam", "recruitment"),
    (r"افتح (?:الخدمات|دليل الخدمات)|open services", "services"),
    (r"افتح (?:الفروع|المؤسسات)|open organizations", "organizations"),
    (r"افتح (?:الخريطه|خريطه الوصول)|open map", "map"),
    (r"open booking page", "plan_visit"),
    (r"(?:كيف بقدر|كيف) اقيم زيارتي|open my reviews", "my_reviews"),
]

def user_intent(t, allowed, language, choice=None, tomorrow=None):
    def offer(name, **args):
        return _call(name, **args) if name in allowed else None
    if t in {"طلباتي", "وين طلباتي", "شو طلباتي", "my requests"}:
        return _say("قصدك حجوزاتك، طلبات الدعم، ولا طلبات التوظيف؟", "Do you mean bookings, support or job applications?", language)
    for pattern, name, args in _USER_READS:
        if re.fullmatch(pattern, t):
            return offer(name, **args)
    for pattern, page in _USER_PAGES:
        if re.fullmatch(pattern, t):
            return offer("open_page", page=page)
    for pattern, args in [(r"(?:اطفي|الغي|سكر) التباين(?: العالي)?|disable high contrast", {"contrast":False}), (r"(?:شغل|فعل) تقليل الحركه", {"reduce_motion":True}), (r"(?:اطفي|الغي) تقليل الحركه", {"reduce_motion":False}), (r"(?:شغل|فعل) تحديد التركيز", {"focus":True})]:
        if re.fullmatch(pattern, t):
            return offer("set_accessibility", **args)
    selected = _selected(choice)
    if t in {"وصلت الفرع", "انا وصلت", "وصلت عالفرع", "i reached the branch"}:
        return offer("track_visit", arriving=True, **selected)
    if t in {"شو الخطوه الجايه", "شو اعمل هسا", "وين صار دوري", "شو حاله زيارتي", "what should i do now"}:
        return offer("track_visit", **selected)
    if t in {"ورجيني تذكرتي", "طلعلي التذكره", "اعرض رمز الزياره", "show my ticket"}:
        return offer("show_qr_pass", **selected)
    if t in {"الغيها", "الغيه", "كنسلها", "كنسله", "cancel it"}:
        return offer("cancel_booking", **selected)
    if isinstance(choice, dict) and choice.get("type") == "slots":
        if t in {"اقرب وقت", "اول وقت متاح", "اختارلي وقت", "earliest time"}:
            items = choice.get("items") or []
            if items and all(isinstance(v,str) and re.fullmatch(r"(?:[01]\d|2[0-3]):[0-5]\d",v) for v in items):
                args = {"date":choice.get("date"), "time":min(items)}
                if choice.get("booking"):
                    return offer("reschedule_booking", booking=choice["booking"], **args)
                if isinstance(choice.get("assistant"),bool) and choice.get("branch") and choice.get("service"):
                    return offer("create_booking", branch=choice["branch"], service=choice["service"], needs_assistant=choice["assistant"], **args)
        if tomorrow and t in {"خليه بكرا", "خليها بكرا", "بكرا بدل اليوم", "move it to tomorrow"}:
            if choice.get("booking"):
                return offer("reschedule_booking", booking=choice["booking"], date=tomorrow)
            if isinstance(choice.get("assistant"),bool) and choice.get("branch") and choice.get("service"):
                return offer("check_availability", branch=choice["branch"], service=choice["service"], needs_assistant=choice["assistant"], date=tomorrow)
    return None


# V3: only signed choice data supplied by the authenticated C# server is used here.
def intelligence_v3(t, allowed, language, role, choice):
    def offer(name, **args):
        return _call(name, **args) if name in allowed else None
    definitions = {
        "شو الفرق بين الحجز مع مساعده وبدون مساعده": ("مع مساعدة لازم يتوفر موظف حسب معادلة الفرع. بدون مساعدة ما بنشترط توفر مرافق، لكن الدوام والسعة وعدم تداخل حجوزاتك لازم يتحققوا.", "Assisted visits require staff capacity; unassisted visits do not. Both require valid hours, service capacity and no overlapping personal booking."),
        "هل تسجيل الوصول يعني انتهت الزياره": ("لا، تسجيل الوصول يثبت إنك وصلت للفرع. انتهاء الزيارة يعتمد على حالة الخدمة الفعلية.", "No. Check-in records arrival; completion is a separate service state."),
    }
    if t in definitions:
        return _say(*definitions[t], language)
    if t in {"اقرالي الصفحه", "اقرا الصفحه", "اقرالي هاي الصفحه", "read this page"}:
        return offer("read_page")
    if t in {"تراجع عن التعديل", "ارجع الاعداد السابق", "undo last change"}:
        return offer("undo_last_change")
    if role != "User":
        return None
    if t in {"افتح التوجيه الداخلي", "دلني داخل الفرع", "وين الاستقبال", "كيف اروح للاستقبال", "open indoor guidance"}:
        return offer("indoor_guidance", **_selected(choice))
    if t in {"شو علي اليوم", "شو عندي اليوم", "شو حجوزاتي اليوم", "my bookings today"}:
        return offer("list_my_bookings", which="today")
    if t in {"شو موعدي الجاي", "my next appointment"}:
        return offer("list_my_bookings", which="upcoming")
    if t in {"شو الجديد بحسابي", "شو اشعاراتي", "في اشعارات جديده", "my notifications"}:
        return offer("list_notifications")
    if t in {"وين سجل عمليات المساعد", "شو عملت بحسابي", "assistant history"}:
        return offer("show_assistant_history")
    if not isinstance(choice, dict) or choice.get("type") != "slots":
        return None
    slots = choice.get("items") or []
    if not isinstance(slots, list) or not all(isinstance(x, str) and re.fullmatch(r"(?:[01]\d|2[0-3]):[0-5]\d", x) for x in slots):
        return None
    # A click uses the same signed list as a spoken ordinal. Never recover an expired selection from prose.
    numbered = re.fullmatch(r"(?:الخيار|option) ([0-9٠-٩]{1,2})", t)
    if numbered:
        i = int(numbered.group(1)) - 1
        if not 0 <= i < len(slots):
            return _say("هالخيار مش موجود. اختار من المواعيد المعروضة.", "That option is not in the displayed slots.", language)
        args = {"date": choice.get("date"), "time": slots[i]}
        if choice.get("booking"):
            return offer("reschedule_booking", booking=choice["booking"], **args)
        if isinstance(choice.get("assistant"), bool) and choice.get("branch") and choice.get("service"):
            return offer("create_booking", branch=choice["branch"], service=choice["service"], needs_assistant=choice["assistant"], **args)
        return _say("حدد نوع المساعدة والفرع والخدمة أولاً.", "Please specify assistance, branch and service first.", language)
    assistance = {"بدون مساعده": False, "بدون مساعده شخص": False, "خليه بدون مساعده": False, "مع مساعده": True, "مع مساعده شخص": True, "خليه مع مساعده": True, "without assistance": False, "with assistance": True}
    if t in assistance:
        if choice.get("booking"):
            return _say("تغيير نوع المساعدة لحجز موجود يحتاج مراجعة تفاصيل الحجز. ما غيّرت نوعه.", "Review the existing booking to change assistance. Its type has not changed.", language)
        if choice.get("branch") and choice.get("service") and choice.get("date"):
            return offer("check_availability", branch=choice["branch"], service=choice["service"], date=choice["date"], needs_assistant=assistance[t])
    return None
