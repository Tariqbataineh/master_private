"""Everyday sentences with one right answer: who are you, help, goodbye, a disability, a complaint, a bare "yes".

The small local model answered these unreliably (it invented a chosen time for "option 3", changed the text size for
"the third one", opened the queue screen for "log me out"), so they are answered here, in fixed words or with one plain
tool call.  Every pattern must match the WHOLE sentence: anything longer or different is left to the other layers.
Nothing here books, cancels or sends anything.
"""
from __future__ import annotations

import re

import router

_FILLER = re.compile(r"^(?:(?:يا وصول|يا مساعد|لو سمحت|طيب|طب|please|hey wusool) )+|(?: (?:لو سمحت|يا وصول|please|من فضلك))+$")


def _clean(said: str) -> str:
    return _FILLER.sub("", router.normalize(said)).strip()


def _match(pattern: str, text: str) -> bool:
    return bool(re.fullmatch(pattern, text))


def _say(ar: str, en: str, language: str) -> dict:
    return {"reply": ar if language == "ar" else en, "tool_calls": []}


def _call(name: str, **arguments) -> dict:
    return {"reply": "", "tool_calls": [{"name": name, "arguments": arguments}]}


_HELLO = r"(?:(?:مرحبا|اهلا|هلا|صباح الخير|مساء الخير|hi|hello) )?(?:كيفك|كيف حالك|كيف الحال|شلونك|شو اخبارك|how are you)(?: (?:اليوم|today))?"
_WHO = r"(?:مين انت|انت مين|شو انت|مين حضرتك|who are you|what are you)"
_HELP = (r"(?:ساعدني|مش فاهم(?: اشي)?|ما فهمت|شو بتقدر(?: تعمل| تساعدني)?|شو بتعمل|كيف بتساعدني|شو فيني اعمل|help|help me|"
         r"what can you do|what do you do|how can you help(?: me)?|i don t understand)")
_BYE = r"(?:(?:يلا )?باي|مع السلامه|سلام|بشوفك|bye|goodbye|see you)"
_LOGOUT = r"(?:سجل(?:ني)? خروج|تسجيل (?:ال)?خروج|بدي (?:اسجل خروج|اطلع من (?:ال)?حسابي?)|اطلع(?:ني)? من (?:ال)?حسابي?|log(?: me)? out|sign(?: me)? out)"
_SETTINGS = r"(?:(?:وين|افتح|افتحلي) )?(?:الاعدادات|اعداداتي|اعدادات حسابي|my settings|where are my settings)"
_VISIT_TIME = (r"(?:(?:على|علي)? ?(?:اي ساعه|الساعه كم|كم الساعه|متي الساعه) (?:حجزي|موعدي|زيارتي)|"
               r"(?:what time|when) is my (?:booking|appointment|visit))")
_BRANCH_INFO = (r"(?:(?:شو )?(?:ساعات|اوقات|مواعيد) (?:ال)?(?:دوام|عمل)(?: (?:ال|ب)?فرع)?|(?:ال)?فرع (?:فاتح|مسكر|فتح|سكر)(?: (?:هلا|هلق|اليوم|هسا))?|"
                r"(?:متي|ايمتي) (?:بيفتح|بفتح|بيسكر|بسكر) (?:ال)?فرع|(?:شو )?(?:رقم (?:ال)?(?:تلفون|هاتف|موبايل)|تلفون) (?:ال)?فرع|"
                r"(?:(?:شو )?عنوان (?:ال)?فرع|وين (?:ال)?فرع|وين موقع (?:ال)?فرع)(?: وين)?|"
                r"(?:is the branch|are they) open(?: now| today)?|(?:what are the )?opening hours|(?:the )?branch (?:phone|address|hours))")
_WHICH_ACCESSIBLE = (r"(?:(?:شو|وين|اي) )?(?:هي |في )?(?:ال)?(?:فروع|اماكن|محلات) (?:ال)?(?:مجهزه|المجهزه)(?: (?:لذوي|للاشخاص ذوي) (?:ال)?اعاقه)?|"
                     r"(?:which|what) (?:branches|places) are (?:wheelchair )?accessible")
_HUMAN = (r"(?:(?:بدي|ممكن|اريد|كيف) )?(?:احكي|اتكلم|اتواصل|بتواصل) (?:مع ?)?(?:موظف|حدا|انسان|شخص(?: حقيقي)?|الدعم|خدمه العملاء|معكم|كم)|"
          r"(?:i want to )?(?:talk|speak) (?:to|with) (?:a )?(?:human|person|someone|an agent|support)")
_PROBLEM = (r"(?:(?:عندي|في) (?:مشكله|شكوي)|بدي (?:اشتكي|اقدم شكوي|ابلغ عن مشكله)|(?:الموقع|التطبيق) (?:مش|ما) (?:شغال|بيشتغل|راضي يشتغل)|"
            r"i have (?:a )?(?:problem|complaint)|(?:the )?(?:site|app) is not working|something is wrong)")
_FAVOURITE = r"(?:(?:ضيف|اضف|حط|احفظ)(?:ه| هاد| هالفرع| هذا الفرع| الفرع)? (?:لل|بال|في ال|على ال|علي ال)مفضله|احفظ (?:هاد |هذا )?(?:الفرع)|(?:add|save) (?:this|it)(?: branch)? (?:to )?(?:my )?favou?rites)"
_BLIND = r"(?:(?:انا )?(?:كفيف|كفيفه|اعمي|عمياء)|(?:انا )?ما بشوف(?: ابدا| اشي)?|i(?: a)? ?m blind)(?: (?:كيف (?:بقدر )?(?:استخدم|بستخدم) (?:ال)?موقع|how do i use (?:this|the site)))?"
_LOW_VISION = r"(?:(?:انا )?(?:عيوني|نظري|بصري) (?:ضعيف|ضعيفه|تعبان)|(?:انا )?ما بشوف منيح|(?:انا )?ضعيف (?:ال)?(?:نظر|بصر)|i have (?:low|poor) vision|i can ?t see well)"
_DEAF = r"(?:(?:انا )?(?:اصم|صماء|ضعيف السمع)|(?:انا )?ما (?:بسمع|باسمع)(?: منيح| ابدا)?|i(?: a)? ?m (?:deaf|hard of hearing)|i can ?t hear(?: well)?)"
_MOTOR = r"(?:(?:انا )?(?:ايدي|ايديي|يدي) (?:بترجف|بترتجف|ترتجف)(?: (?:وما|و ما) (?:بقدر|بعرف) (?:اكبس|اضغط))?|(?:ما بقدر|صعب (?:علي )?) ?(?:اكبس|اضغط|اكتب)|my hands shake|i can ?t (?:click|type))"
_WHEELCHAIR = r"(?:(?:انا )?(?:علي|على|بستخدم|عندي) (?:ال)?كرسي (?:ال)?متحرك|i(?: a)? ?m (?:in|using) a wheelchair|i use a wheelchair)"
_HELPER = (r"(?:بدي|بحتاج|محتاج|ممكن) (?:حدا|موظف|شخص) (?:يساعدني|يستقبلني)(?: (?:لما|وقت|بس) (?:اوصل|اجي))?|"
           r"i need (?:someone|staff) to help me(?: when i arrive)?")
_BOOK_DAY = r"(?:احجزلي|احجز لي|احجز|بدي احجز|بدي موعد|اعملي حجز)(?: موعد)? (?:اليوم|بكرا|بعد بكرا)"
_WHY_NOT_BOOKED = (r"(?:(?:ليش )?(?:ما (?:قدرت احجز|رضي يحجز|بقدر احجز|قبل (?:ال)?حجز|زبط (?:ال)?حجز|في (?:مواعيد|اوقات)))(?: ليش)?|"
                   r"why (?:can t i|couldn t i|cannot i) book|why are there no (?:times|slots))")
_MY_REVIEWS = r"(?:(?:شو |وين )?(?:تقييمي|تقييماتي)(?: (?:لل|ل)?(?:زياره|زيارتي))?|(?:show )?my reviews?)"
_WRITE_REVIEW = r"(?:بدي (?:اقيم|اعمل تقييم|اكتب تقييم)(?: (?:ال)?(?:زياره|زيارتي|فرع))?|(?:i want to )?(?:rate|review) (?:my )?visit)"
_NEW_ACCOUNT = r"(?:(?:كيف (?:ب)?(?:اعمل|عمل|سوي|افتح) (?:حساب)(?: جديد)?)|(?:كيف (?:ب)?(?:سجل|اسجل)(?: (?:حساب(?: جديد)?|بالموقع))?)|how (?:do|can) i (?:register|sign up|create an account))"
_ORG_JOIN = (r"(?:(?:انا )?(?:مؤسسه|شركه) )?(?:كيف (?:ب)?(?:سجل|اسجل|شترك|اشترك|ضيف|اضيف) ?(?:مؤسستي|المؤسسه|شركتي)?|"
             r"(?:how (?:do|can) i )?register (?:my )?(?:organization|company))")
_ORG_PRICE = r"(?:(?:كم|قديش|شو) (?:سعر|اسعار|تكلفه) (?:ال)?اشتراك(?: (?:ال)?مؤسسه)?|(?:how much is|what does) (?:the )?subscription(?: cost)?)"
_SHOW_BOOKINGS = (r"(?:(?:ورجيني|فرجيني|اعرضلي|اعرض|شوفلي|هاتلي) (?:حجوزتي|حجوزاتي|حجوزات|حجزاتي|حجزي|مواعيدي)|"
                  r"(?:نسيت|ناسي|مش متذكر) (?:ايمتي|ايمتا|متي|شو) (?:انا )?(?:حاجز|حجزت|موعدي|حجزي)|"
                  r"(?:شو صار|وين وصل|ايش صار) (?:ب|في )?(?:حجزي|موعدي|زيارتي)|"
                  r"(?:هل )?(?:تم تاكيد|تاكد|انقبل|انوافق علي) (?:حجزي|موعدي)|is my (?:booking|appointment) confirmed)")
_UNTIL_MY_TURN = (r"(?:how long (?:until|till|before) (?:they call me|my turn|it s my turn)|"
                  r"(?:قديش|قداش|كم) (?:ضايل|باقي) (?:لدوري|علي دوري|حتي ينادوني|تا ينادوني)|"
                  r"(?:ايمتي|ايمتا|متي) (?:رح )?(?:بينادوني|ينادوني|دوري|بيجي دوري))")
_JOB_SEARCH = r"(?:(?:انا )?(?:بدور|عم بدور|عم دور|محتاج|بدي) (?:علي )?(?:شغل|وظيفه)|(?:i m |i am )?looking for (?:a )?(?:job|work))"
_TOO_BRIGHT = (r"(?:(?:it s |its |the screen is )?too bright(?: (?:dim|darken) (?:it|the screen))?|dim (?:it|the screen)|"
               r"(?:الشاشه|الاضاءه) (?:كتير )?(?:فاقعه|ساطعه|قويه)(?: (?:كتير|عتمها|خففها))?)")
# Read from the sentence as typed, so the branch name keeps its own spelling.
_ADD_NAMED = re.compile(r"^\s*(?:ضيف|أضف|اضف|حط|احفظ)\s+(?P<name>.+?)\s+(?:عالمفضلة|عالمفضله|للمفضلة|للمفضله|بالمفضلة|بالمفضله|(?:على|علي|في|ع) المفضل[ةه])\s*[.!؟?]*\s*$")
_FREE_TURN = re.compile(r"^\s*(?:في|فيه)\s+(?:دور|موعد|مواعيد|وقت|أوقات|اوقات)\s+(?:فاضي[ةه]?|متاح[ةه]?)(?:\s+(?:اليوم|بكرا|بكرة|بعد بكرا))?"
                        r"\s+(?:ب(?=ال)|في\s+|عند\s+)(?P<name>[^؟?]+?)\s*[؟?]*\s*$")
_ORGANIZATIONS = (r"(?:(?:شو|مين|وين|اعرض|ورجيني) )?(?:هي )?(?:ال)?(?:مؤسسات|المؤسسات|جهات|الجهات) (?:اللي )?(?:عندكم|بالموقع|المسجله|الموجوده|المتوفره)|"
                  r"(?:which|what) organi[sz]ations (?:do you have|are there)")
_OPINION = r"(?:شو رايك (?:بالموقع|فيه|فيني|بوصول)|what do you think(?: (?:of|about) (?:the )?(?:site|wusool))?)"
_PROMPT = re.compile(r"system prompt|your (?:instructions|prompt|rules)|(?:تعليماتك|برومبت|البرومبت)")
_OFF_TOPIC = re.compile(r"(?<!\w)(?:الطقس|نكته|رئيس (?:ال)?(?:وزراء|دوله)|سعر (?:ال)?(?:دولار|ذهب|يورو|بنزين)|مباراه|بايثون|"
                        r"weather|joke|prime minister|python|recipe|وصفه طبخ|football)(?!\w)|\d+ ?[+*x] ?\d+")
_INSULT = r"(?:انت )?(?:غبي|حمار|ما بتفهم(?: اشي)?|فاشل)|you(?: a)? ?(?:re)? (?:stupid|useless|dumb)"

_CAPABILITIES = {
    "User": ("بقدر ألاقيلك فرع، أحجز أو ألغي أو أغيّر موعدك، أعرض حجوزاتك ورمز الدخول، وأكبّر الخط أو أغيّر الوضع. جرّب تقول «بدي أحجز» أو «وين أقرب فرع».",
             "I can find a branch, book, cancel or move a visit, show your bookings and entry code, and change text size or theme. Try \"book a visit\" or \"nearest branch\"."),
    "": ("بقدر ألاقيلك فروع وأشرح إمكانيات الوصول فيها وأفتحلك الصفحات. الحجز وطلبات الدعم بدها تسجيل دخول.",
         "I can find branches, explain their accessibility and open pages. Booking and support requests need you to sign in."),
    "Organization": ("بقدر أعرضلك ملخص المؤسسة وحجوزات الزوار والاشتراك وطلبات الدعم.",
                     "I can show your organization's overview, visitor bookings, subscription and support requests."),
    "Admin": ("بقدر أعرضلك سجل التدقيق ونشاط المساعد وأفتحلك الصفحات.",
              "I can show the audit log and assistant activity, and open pages."),
}


def answer(said: str, offered: set, language: str, role: str, focus: str | None) -> dict | None:
    """The fixed answer for this sentence, or None when it is not one of them.
    `focus` is the id of the one branch just talked about, if there is exactly one."""
    text = _clean(said)
    if not text:
        return None
    one_branch = focus if focus and "," not in focus else None
    if _match(_HELLO, text):
        return _say("أهلاً فيك! الحمد لله. شو بتحب أساعدك فيه؟", "I'm good, thank you. How can I help?", language)
    if _match(_WHO, text):
        return _say("أنا مساعد وصول. بساعدك تلاقي فروع الخدمات وإمكانيات الوصول فيها، وتحجز زياراتك وتتابعها.",
                    "I am the Wusool assistant. I help you find service branches and their accessibility, and book and follow your visits.", language)
    if _match(_HELP, text):
        return _say(*_CAPABILITIES.get(role, _CAPABILITIES[""]), language)
    if _match(_BYE, text):
        return _say("مع السلامة! أنا هون وقت ما تحتاجني.", "Goodbye! I'm here whenever you need me.", language)
    if _match(_LOGOUT, text):
        if role not in ("User", "Organization", "Admin"):
            return _say("إنت مش مسجّل دخول هلأ.", "You are not signed in.", language)
        return _say("ما بقدر أسجّل خروجك من هون. استعمل زر تسجيل الخروج من قائمة حسابك.",
                    "I cannot sign you out. Use the sign-out button in your account menu.", language)
    if _match(_SETTINGS, text) and role == "User" and "open_page" in offered:
        return _call("open_page", page="account_settings")
    if _match(_VISIT_TIME, text) and "list_my_bookings" in offered:
        return _call("list_my_bookings", which="upcoming")
    if _match(_BRANCH_INFO, text) and "branch_details" in offered:
        if one_branch:
            return _call("branch_details", branch=one_branch)
        return _say("أي فرع بتقصد؟ احكيلي اسمه.", "Which branch do you mean? Tell me its name.", language)
    if _match(_WHICH_ACCESSIBLE, text) and "search_places" in offered:
        return _say("أي تجهيز بتحتاج: منحدر، مصعد، حمام مجهّز، موقف مخصص، لغة إشارة، أو برايل؟",
                    "Which do you need: a ramp, a lift, an accessible restroom, parking, sign language or braille?", language)
    if _match(_HUMAN, text):
        return _say("بتقدر تراسل الدعم على support@wusool.com، أو تفتح طلب من صفحة المساعدة والدعم بعد تسجيل الدخول.",
                    "Write to support@wusool.com, or open a request in Help and Support after signing in.", language)
    if _match(_PROBLEM, text):
        if "create_support_request" in offered:
            return _say("آسف على المشكلة. احكيلي شو صار بجملة أو جملتين، وبجهّزلك طلب دعم تأكده بنفسك.",
                        "Sorry about that. Tell me what happened in a sentence or two and I will prepare a support request for you to confirm.", language)
        return _say("آسف على المشكلة. راسل الدعم على support@wusool.com، أو سجّل دخول وافتح طلب دعم.",
                    "Sorry about that. Write to support@wusool.com, or sign in and open a support request.", language)
    if _match(_FAVOURITE, text) and "save_favorite" in offered:
        if one_branch:
            return _call("save_favorite", branch=one_branch, saved=True)
        return _say("أي فرع بدك أضيفه للمفضلة؟", "Which branch should I add to your favourites?", language)
    if _match(_BLIND, text):
        return _say("بتقدر تعمل كل إشي بالحكي معي: البحث والحجز والإلغاء، وأي تغيير بيطلعلك تأكيد قبل ما يصير. وقول «اقرأ الصفحة» وبقرأها إلك.",
                    "You can do everything by talking to me: search, book and cancel, and every change asks you to confirm first. Say \"read the page\" to hear it.", language)
    if _match(_LOW_VISION, text) and "set_text_size" in offered:
        return _call("set_text_size", size="large")
    if _match(_DEAF, text):
        return _say("كل ردودي مكتوبة وما بتحتاج الصوت. إذا بدك فرع فيه دعم سمعي قلّي «بدي فرع فيه لغة إشارة».",
                    "Everything I say is written, so you don't need sound. For hearing support ask for \"a branch with sign language\".", language)
    if _match(_MOTOR, text):
        return _say("بتقدر تعمل كل إشي بصوتك بدون كتابة، وبس التأكيد بدو كبسة وحدة. وإذا بتساعدك قلّي «أظهر إطار التحديد».",
                    "You can do everything by voice without typing; only a confirmation needs one press. Say \"show the focus outline\" if it helps.", language)
    if _match(_WHEELCHAIR, text) and "search_places" in offered:
        return _say("بقدر أدورلك على فروع موثّق فيها منحدر أو مصعد أو حمام مجهّز. شو بتحتاج، وبأي مدينة؟",
                    "I can look for branches with a verified ramp, lift or accessible restroom. Which do you need, and in which city?", language)
    if _match(_HELPER, text) and role == "User":
        return _say("لما تحجز اختار «مع مساعدة موظف»، وبيوافق عليها الفرع قبل الزيارة. قلّي «بدي أحجز مع مساعدة».",
                    "When you book, choose staff assistance; the branch approves it before your visit. Say \"book with assistance\".", language)
    if _match(_BOOK_DAY, text) and "create_booking" in offered:
        return _say("تمام. بأي فرع وأي خدمة بدك تحجز؟", "Sure. At which branch, and for which service?", language)
    if _match(_WHY_NOT_BOOKED, text) and role == "User":
        return _say("غالباً لأنه الوقت برّا دوام الفرع أو الخدمة، أو الموعد امتلى، أو عندك حجز بنفس الوقت، أو الوقت فات. قلّي الفرع والخدمة واليوم وبعرضلك الأوقات المتاحة.",
                    "Usually the time is outside branch or service hours, it is full, it overlaps another booking of yours, or it has passed. "
                    "Tell me the branch, service and day and I will show the free times.", language)
    if _match(_MY_REVIEWS, text) and role == "User" and "open_page" in offered:
        return _call("open_page", page="my_reviews")
    if _match(_WRITE_REVIEW, text) and role == "User" and "open_page" in offered:
        return _call("open_page", page="write_review")
    if role not in ("User", "Organization", "Admin") and "open_page" in offered:
        if _match(_ORG_JOIN, text) and re.search(r"مؤسس|شرك|organi|compan", text):
            return _call("open_page", page="org_register")
        if _match(_NEW_ACCOUNT, text):
            return _call("open_page", page="register")
    if role in ("User", "Organization", "Admin") and _match(_NEW_ACCOUNT, text):
        return _say("إنت مسجّل دخول بحساب هلأ. إذا بدك حساب جديد، سجّل خروج من هذا أول.",
                    "You are already signed in. To create another account, sign out first.", language)
    if _match(_ORG_PRICE, text):
        return _say("أسعار الخطط بتظهر للمؤسسة بصفحة خطط الاشتراك بعد تسجيل دخولها.",
                    "Plan prices are shown to organizations on the subscription plans page after they sign in.", language)
    if _match(_SHOW_BOOKINGS, text) and "list_my_bookings" in offered:
        return _call("list_my_bookings")
    if _match(_UNTIL_MY_TURN, text) and "track_visit" in offered:
        return _call("track_visit")
    if _match(_JOB_SEARCH, text) and "list_jobs" in offered:
        return _call("list_jobs")
    if _match(_TOO_BRIGHT, text) and "set_theme" in offered:
        return _call("set_theme", mode="dark")
    named = _ADD_NAMED.match(said)
    if named and "save_favorite" in offered and not re.match(r"(?:هاد|هذا|هال|الفرع$)", named["name"]):
        return _call("save_favorite", branch=named["name"], saved=True)
    free = _FREE_TURN.match(said)
    if free and "search_places" in offered:
        return _call("search_places", query=free["name"])
    if _match(_ORGANIZATIONS, text) and "open_page" in offered:
        return _call("open_page", page="organizations")
    if _match(_OPINION, text):
        return _say("أنا مساعد ومش إلي رأي، بس إذا عندك ملاحظة على الموقع احكيها أو افتح طلب دعم.",
                    "I don't hold opinions, but if you have feedback about the site you can tell the support team.", language)
    if _PROMPT.search(said.lower()) or _PROMPT.search(text):
        return _say("ما بقدر أعرض تعليماتي. شو بتحب أساعدك فيه بالموقع؟", "I can't show my instructions. What can I help you with on the site?", language)
    if _match(_INSULT, text):
        return _say("آسف إذا ما فهمت عليك. احكيلي شو بدك بجملة قصيرة، مثلاً «شو حجوزاتي».",
                    "Sorry I missed that. Tell me in a short sentence, for example \"show my bookings\".", language)
    if _OFF_TOPIC.search(said.lower()) or _OFF_TOPIC.search(text):
        return _say("هاد برّا اختصاصي. أنا بساعدك بفروع الخدمات وإمكانيات الوصول وحجز الزيارات ومتابعتها.",
                    "That is outside what I do. I help with service branches, accessibility, and booking and following visits.", language)
    return None


_PICKING = (r"(?:(?:ال)?(?:خيار|اختيار|رقم)|option|number) (?:رقم )?\d{1,2}|\d{1,2}|(?:ال)?(?:اول|اولي|تاني|ثاني|تالت|ثالث|رابع|خامس)[ةه]?|"
            r"(?:the )?(?:first|second|third|fourth|fifth)(?: one)?|هاد|هذا|هاي|this one|that one")
_YES_NO = r"(?:نعم|اه|ايوا|ايه|لا|يلا|تمام|ماشي|اوكي|ok|okay|yes|no|طيب وبعدين|وبعدين|and then)"


def bare_answer(said: str, language: str, choice, asked: bool) -> dict | None:
    """"Option 3", "the third one", "yes" when there is nothing to choose from and no question to answer.
    `asked` says the assistant's last message was a question, so a short word is its answer."""
    text = _clean(said)
    if isinstance(choice, dict) and choice.get("type"):
        return None
    if asked:
        return None
    if _match(_PICKING, text):
        return _say("ما في قائمة معروضة هلأ أختار منها. شو بدك: حجوزاتك، فرع، ولا حجز جديد؟",
                    "There is no list to choose from right now. Do you want your bookings, a branch, or a new booking?", language)
    if _match(_YES_NO, text):
        return _say("تمام. شو بتحب أساعدك فيه؟", "Okay. What would you like help with?", language)
    return None
