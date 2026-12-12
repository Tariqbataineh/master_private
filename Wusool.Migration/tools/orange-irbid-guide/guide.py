"""Walking directions inside Orange Coding Academy - Irbid, in Arabic and English.

The building is described from the reception desk (the hub).  Every instruction carries its source:
  "owner"  = told by the person who knows the building (the user who supplied the videos)
  "video"  = read from the walkthrough footage
Directions are never invented: a pair of places without a written route is refused, not guessed.
"""
from __future__ import annotations

PLACES = {
    "courtyard": {"ar": "الساحة الخارجية", "en": "the outside courtyard",
                  "hint_ar": "ساحة المبنى وكشك الحارس", "hint_en": "Outside, by the guard booth"},
    "entrance": {"ar": "بسطة المدخل عند الباب الزجاجي", "en": "the entrance landing at the glass door",
                 "hint_ar": "البسطة عند الباب الزجاجي الرئيسي تحت لافتة Orange Digital Village Irbid",
                 "hint_en": "The landing at the main glass door below the Orange Digital Village Irbid sign"},
    "reception": {"ar": "الاستقبال", "en": "the reception",
                  "hint_ar": "مكتب الاستقبال تحت لافتة FAB LAB", "hint_en": "The desk under the FAB LAB sign"},
    "right_corridor": {"ar": "الممر الأيمن (الغرف الزجاجية)", "en": "the right-hand corridor (glass rooms)",
                       "hint_ar": "ممر فيه غرف زجاجية وجدار عليه أرقام", "hint_en": "Corridor with glass rooms and the binary-digit wall"},
    "training_hall": {"ar": "قاعة التدريس", "en": "the training room",
                      "hint_ar": "القاعة الكبيرة بالطاولات البيضاء", "hint_en": "The big hall with white tables"},
    "coaches_room": {"ar": "غرفة الكوتشات", "en": "the coaches' room",
                     "hint_ar": "مكتب زجاجي فيه مكاتب العمل", "hint_en": "Glass office with work desks"},
    "manager_office": {"ar": "مكتب المدير", "en": "the manager's office",
                       "hint_ar": "غرفة صغيرة بنهاية الممر ببرداية برتقالية", "hint_en": "Small room at the corridor end with an orange blind"},
    "left_corridor": {"ar": "الممر الأيسر", "en": "the left-hand corridor",
                      "hint_ar": "الممر بين الاستقبال وغرفة الطاولات", "hint_en": "The corridor between reception and the table room"},
    "kitchen": {"ar": "المطبخ", "en": "the kitchen",
                "hint_ar": "منطقة الاستراحة: رسومات أكل على الحائط وطاولة وكراسي", "hint_en": "Break area: food drawings on the wall, a table and chairs"},
    "bathroom": {"ar": "ممر الحمامات", "en": "the restroom corridor",
                 "hint_ar": "ممر الحمامات مقابل المطبخ", "hint_en": "The restroom corridor opposite the kitchen"},
    "accessible_wc": {"ar": "حمام ذوي الإعاقة", "en": "the accessible restroom",
                      "hint_ar": "أول باب على اليمين عند دخول ممر الحمامات", "hint_en": "First door on the right when entering the restroom corridor"},
    "regular_wc": {"ar": "الحمام العادي", "en": "the regular restroom",
                   "hint_ar": "الباب الثاني على اليمين عند دخول ممر الحمامات", "hint_en": "Second door on the right when entering the restroom corridor"},
    "side_stair_door": {"ar": "الباب الجانبي للدرج عند البسطة", "en": "the side stair door at the landing",
                        "hint_ar": "على اليسار عند أعلى المنحدر، قبل الباب الزجاجي الرئيسي",
                        "hint_en": "On the left at the top of the ramp, before the main glass door"},
    "interior_stairs": {"ar": "أسفل الدرج الداخلي", "en": "the foot of the interior stairs",
                       "hint_ar": "مقابل المطبخ، بجانب ممر الحمامات", "hint_en": "Opposite the kitchen, beside the restroom corridor"},
    "table_room": {"ar": "غرفة الطاولات", "en": "the table room",
                   "hint_ar": "آخر الممر الأيسر", "hint_en": "At the end of the left-hand corridor"},
}

# Places a visitor can ask to go to.
DESTINATIONS = ["manager_office", "reception", "kitchen", "bathroom", "coaches_room", "training_hall",
                "accessible_wc", "regular_wc", "side_stair_door", "interior_stairs", "table_room"]

UNVERIFIED = {
    "stair_connection": "Whether the stairs behind the side door connect to the interior stairs.",
    "right_corridor_second_door_and_big_hall": "What lies beyond the second door on the right and how to reach the big hall.",
    "for_guests_only": "Whether the door marked For Guests Only is the accessible restroom.",
    "dimensions_and_ramp_slope": "Dimensions and ramp slope are estimates; no measurements are available.",
}

LEFT_FROM_RECEPTION = ("owner", "من الاستقبال اتجه يسار وامشِ في الممر.",
                       "From reception, turn left and follow the corridor.")
RESTROOM_CORRIDOR = ("owner", "عند المطبخ ادخل ممر الحمامات المقابل له.",
                     "At the kitchen, enter the restroom corridor opposite it.")
WC_CORRIDOR_BACK = ("owner", "ارجع إلى مدخل ممر الحمامات المقابل للمطبخ، ثم اتبع الممر الرئيسي باتجاه الاستقبال.",
                    "Return to the restroom corridor entrance opposite the kitchen, then follow the main corridor toward reception.")

ACCESSIBLE_DOOR = ("owner", "حمام ذوي الإعاقة أول باب على يمينك.", "The accessible restroom is the first door on your right.")
REGULAR_DOOR = ("owner", "الحمام العادي ثاني باب على يمينك.", "The regular restroom is the second door on your right.")

# steps: (source, arabic, english)
FROM_RECEPTION = {
    "manager_office": [
        ("owner", "من الاستقبال اتجه يمين وامشِ في الممر.", "From the reception turn right and walk down the corridor."),
        ("owner", "مكتب المدير هو آخر مكتب قدامك في نهاية الممر.", "The manager's office is the last office facing you at the end of the corridor."),
    ],
    "coaches_room": [
        ("owner", "من الاستقبال اتجه يمين وكمّل للأمام.", "From the reception turn right and keep going forward."),
        ("owner", "اترك أول غرفة على يسارك، وغرفة الكوتشات هي الغرفة الثانية على اليسار.",
                  "Skip the first room on your left; the coaches' room is the second room on the left."),
        ("owner", "هي بجانب مكتب المدير مباشرة.", "It is right next to the manager's office."),
    ],
    "training_hall": [
        ("owner", "من الاستقبال اتجه يمين وامشِ في الممر.", "From the reception turn right and walk down the corridor."),
        ("video", "أول غرفة زجاجية على يسارك، بابها زجاج مطفّى مكتوب عليه Orange، هي قاعة التدريس.",
                  "The first glass room on your left, with the frosted door marked Orange, is the training room."),
        ("owner", "لقاعة التدريس باب رئيسي ومدخل صغير.", "The training room has a main door and a smaller entrance."),
    ],
    "kitchen": [
        ("owner", "من الاستقبال اتجه يسار وامشِ في الممر.", "From the reception turn left and walk down the corridor."),
        ("owner", "المطبخ على يمينك.", "The kitchen is on your right."),
    ],
    "bathroom": [LEFT_FROM_RECEPTION, RESTROOM_CORRIDOR],
    "accessible_wc": [LEFT_FROM_RECEPTION, RESTROOM_CORRIDOR, ACCESSIBLE_DOOR],
    "regular_wc": [LEFT_FROM_RECEPTION, RESTROOM_CORRIDOR, REGULAR_DOOR],
    "interior_stairs": [LEFT_FROM_RECEPTION,
                        ("owner", "توقّف عند أسفل الدرج الداخلي المقابل للمطبخ، بجانب ممر الحمامات.",
                         "Stop at the foot of the interior stairs opposite the kitchen, beside the restroom corridor.")],
    "table_room": [LEFT_FROM_RECEPTION,
                   ("owner", "كمّل لآخر الممر؛ هناك غرفة الطاولات.", "Continue to the end of the corridor to the table room.")],
}

MAIN_DOOR_IN = ("video", "ادخل من الباب الزجاجي الرئيسي؛ الاستقبال قدّامك.",
                "Enter through the main glass door; reception is straight ahead.")
MAIN_DOOR_OUT = ("owner", "اطلع من الباب الزجاجي الرئيسي إلى البسطة.", "Exit through the main glass door onto the landing.")
OUTSIDE_APPROACH = ("video", "اتجه نحو المدخل تحت لافتة Orange Digital Village Irbid.",
                    "Head toward the entrance under the Orange Digital Village Irbid sign.")
WALKING_UP = ("owner", "اطلع الدرجتين إلى البسطة أمام الباب الزجاجي.", "Go up the two steps to the landing in front of the glass door.")
WALKING_DOWN = ("owner", "انزل الدرجتين من البسطة إلى الساحة الخارجية.", "Go down the two steps from the landing to the outside courtyard.")
RAMP_UP = ("owner", "خذ المنحدر الطولي على يسار المدخل واطلع عليه حتى البسطة.",
           "Take the long ramp on the left as you face the entrance and follow it up to the landing.")
RAMP_DOWN = ("owner", "من البسطة، اتبع المنحدر الطولي نزولًا إلى الساحة الخارجية.",
             "From the landing, follow the long ramp down to the outside courtyard.")
SIDE_DOOR = ("owner", "توقّف عند الباب الجانبي على اليسار عند أعلى المنحدر، قبل الباب الزجاجي الرئيسي.",
             "Stop at the side door on the left at the top of the ramp, before the main glass door.")

TO_RECEPTION = {
    "courtyard": [OUTSIDE_APPROACH, WALKING_UP, MAIN_DOOR_IN],
    "entrance": [MAIN_DOOR_IN],
    "side_stair_door": [MAIN_DOOR_IN],
    "right_corridor": [("video", "ارجع في الممر باتجاه الاستقبال (لافتة FAB LAB).", "Walk back along the corridor to the reception (FAB LAB sign).")],
    "training_hall": [
        ("video", "اطلع من باب القاعة الزجاجي إلى الممر، وارجع باتجاه الاستقبال (لافتة FAB LAB).",
                  "Leave the hall through its glass door into the corridor and walk back to the reception (FAB LAB sign)."),
    ],
    "coaches_room": [("video", "اطلع إلى الممر وارجع باتجاه الاستقبال (لافتة FAB LAB).", "Step out into the corridor and walk back to the reception (FAB LAB sign).")],
    "manager_office": [("video", "اطلع إلى الممر وارجع باتجاه الاستقبال (لافتة FAB LAB).", "Step out into the corridor and walk back to the reception (FAB LAB sign).")],
    "left_corridor": [("video", "ارجع في الممر باتجاه الاستقبال (لافتة FAB LAB).", "Walk back along the corridor to the reception (FAB LAB sign).")],
    "kitchen": [("video", "اطلع من المطبخ وارجع في الممر باتجاه الاستقبال (لافتة FAB LAB).", "Leave the kitchen and walk back along the corridor to the reception (FAB LAB sign).")],
    "bathroom": [WC_CORRIDOR_BACK],
    "accessible_wc": [WC_CORRIDOR_BACK],
    "regular_wc": [WC_CORRIDOR_BACK],
    "interior_stairs": [("owner", "من أسفل الدرج ارجع إلى الممر الرئيسي باتجاه الاستقبال.",
                        "From the foot of the stairs, follow the main corridor back toward reception.")],
    "table_room": [("owner", "اطلع من غرفة الطاولات وارجع في الممر باتجاه الاستقبال.",
                   "Leave the table room and follow the corridor back to reception.")],
}

FROM_RECEPTION.update(entrance=[MAIN_DOOR_OUT], courtyard=[MAIN_DOOR_OUT, WALKING_DOWN],
                      side_stair_door=[MAIN_DOOR_OUT, SIDE_DOOR])

WALKING_ENTRY = {
    ("courtyard", "entrance"): [OUTSIDE_APPROACH, WALKING_UP],
    ("entrance", "courtyard"): [WALKING_DOWN],
    ("courtyard", "side_stair_door"): [OUTSIDE_APPROACH, WALKING_UP, SIDE_DOOR],
    ("side_stair_door", "courtyard"): [WALKING_DOWN],
    ("entrance", "side_stair_door"): [SIDE_DOOR],
}

# Only explicitly documented routes without a stair segment. Ramp dimensions and slope are unmeasured.
WHEELCHAIR_ROUTES = {
    ("courtyard", "reception"): [OUTSIDE_APPROACH, RAMP_UP, MAIN_DOOR_IN],
    ("courtyard", "entrance"): [OUTSIDE_APPROACH, RAMP_UP],
    ("entrance", "reception"): [MAIN_DOOR_IN],
    ("reception", "entrance"): [MAIN_DOOR_OUT],
    ("entrance", "courtyard"): [RAMP_DOWN],
    ("reception", "courtyard"): [MAIN_DOOR_OUT, RAMP_DOWN],
}

# along the right-hand corridor, starting from the reception end
CORRIDOR_ORDER = ["training_hall", "coaches_room", "manager_office"]
CORRIDOR_NEXT = {
    ("training_hall", "coaches_room"): [("owner", "اطلع من القاعة وكمّل في الممر بعيداً عن الاستقبال؛ غرفة الكوتشات هي الغرفة التالية على نفس الجهة.",
                                                 "Leave the hall and keep going along the corridor away from the reception; the coaches' room is the next room on the same side.")],
    ("training_hall", "manager_office"): [("owner", "اطلع من القاعة وكمّل في الممر بعيداً عن الاستقبال لآخره؛ مكتب المدير هو آخر مكتب قدامك.",
                                                   "Leave the hall and keep going along the corridor, away from the reception, to its end; the manager's office is the last office facing you.")],
    ("coaches_room", "manager_office"): [("owner", "مكتب المدير بجانب غرفة الكوتشات مباشرة، كمّل في الممر لآخره وهو آخر مكتب قدامك.",
                                                  "The manager's office is right next to the coaches' room: continue to the end of the corridor, the last office facing you.")],
}


# walking back toward the reception: no "left/right" here, they flip when you turn around
CORRIDOR_BACK = {
    ("coaches_room", "training_hall"): [("video", "اطلع من الغرفة وارجع في الممر باتجاه الاستقبال؛ قاعة التدريس هي أول غرفة زجاجية في الممر من جهة الاستقبال، بابها مطفّى مكتوب عليه Orange.",
                                                  "Step out and walk back along the corridor toward the reception; the training room is the first glass room from the reception end, its frosted door marked Orange.")],
    ("manager_office", "training_hall"): [("video", "اطلع من المكتب وارجع في الممر باتجاه الاستقبال؛ قاعة التدريس هي أول غرفة زجاجية في الممر من جهة الاستقبال، بابها مطفّى مكتوب عليه Orange.",
                                                   "Step out and walk back along the corridor toward the reception; the training room is the first glass room from the reception end, its frosted door marked Orange.")],
    ("manager_office", "coaches_room"): [("owner", "اطلع من المكتب؛ غرفة الكوتشات هي الغرفة المجاورة له مباشرة في الممر باتجاه الاستقبال.",
                                                  "Step out; the coaches' room is the room right next to the manager's office, back toward the reception.")],
}


# Places that sit next to each other (the kitchen, the restroom corridor opposite it and the interior stairs beside that
# corridor): going between them does not pass through the reception.
DIRECT = {
    ("kitchen", "bathroom"): [RESTROOM_CORRIDOR],
    ("kitchen", "accessible_wc"): [RESTROOM_CORRIDOR, ACCESSIBLE_DOOR],
    ("kitchen", "regular_wc"): [RESTROOM_CORRIDOR, REGULAR_DOOR],
    ("kitchen", "interior_stairs"): [("owner", "الدرج الداخلي مقابل المطبخ، بجانب ممر الحمامات. توقّف عند أسفله.",
                                      "The interior stairs are opposite the kitchen, beside the restroom corridor. Stop at their foot.")],
    ("bathroom", "kitchen"): [("owner", "ارجع إلى مدخل ممر الحمامات؛ المطبخ مقابله.",
                               "Go back to the restroom corridor entrance; the kitchen is opposite it.")],
    ("bathroom", "accessible_wc"): [ACCESSIBLE_DOOR],
    ("bathroom", "regular_wc"): [REGULAR_DOOR],
    ("accessible_wc", "regular_wc"): [("owner", "الحمام العادي هو الباب اللي بعد حمام ذوي الإعاقة مباشرة.",
                                       "The regular restroom is the door right after the accessible restroom.")],
    ("regular_wc", "accessible_wc"): [("owner", "حمام ذوي الإعاقة هو الباب اللي قبل الحمام العادي، أول باب في ممر الحمامات.",
                                       "The accessible restroom is the door before the regular one, the first door of the restroom corridor.")],
    ("interior_stairs", "kitchen"): [("owner", "المطبخ مقابل الدرج الداخلي.", "The kitchen is opposite the interior stairs.")],
    ("interior_stairs", "bathroom"): [("owner", "ممر الحمامات بجانب الدرج الداخلي، مقابل المطبخ.",
                                       "The restroom corridor is beside the interior stairs, opposite the kitchen.")],
}


def route(origin: str, destination: str, lang: str = "ar", mode: str = "walking") -> dict:
    """Return {"ok", "steps": [...text], "sources": [...], "message"}; refuses rather than guesses."""
    if origin not in PLACES or destination not in PLACES:
        return {"ok": False, "message": "Unknown place."}
    if mode not in ("walking", "wheelchair"):
        return {"ok": False, "message": "Unknown route mode."}
    idx = 1 if lang == "ar" else 2
    here = PLACES[origin][lang]
    if origin == destination:
        text = f"أنت بالفعل في {here}." if lang == "ar" else f"You are already at {here}."
        return {"ok": True, "steps": [text], "sources": ["owner"], "arrived": True}

    if mode == "wheelchair":
        steps = WHEELCHAIR_ROUTES.get((origin, destination))
    elif {origin, destination} == {"side_stair_door", "interior_stairs"}:
        steps = None
    elif (origin, destination) in DIRECT:
        steps = DIRECT[(origin, destination)]
    elif (origin, destination) in WALKING_ENTRY:
        steps = WALKING_ENTRY[(origin, destination)]
    elif origin == "reception":
        steps = FROM_RECEPTION.get(destination)
    elif destination == "reception":
        steps = TO_RECEPTION.get(origin)
    elif (origin, destination) in CORRIDOR_NEXT:
        steps = CORRIDOR_NEXT[(origin, destination)]
    elif (origin, destination) in CORRIDOR_BACK:
        steps = CORRIDOR_BACK[(origin, destination)]
    elif origin == "right_corridor" and destination in CORRIDOR_ORDER:
        # This landmark does not identify which end of the corridor the visitor is facing.
        steps = TO_RECEPTION[origin] + FROM_RECEPTION[destination]
    else:
        back, forward = TO_RECEPTION.get(origin), FROM_RECEPTION.get(destination)
        steps = back + forward if back and forward else None
    if not steps:
        msg = "ما عندي طريق مكتوب لهذا المسار." if lang == "ar" else "I do not have a written route for that trip."
        return {"ok": False, "message": msg}
    return {"ok": True, "steps": [s[idx] for s in steps], "sources": [s[0] for s in steps], "arrived": False}
