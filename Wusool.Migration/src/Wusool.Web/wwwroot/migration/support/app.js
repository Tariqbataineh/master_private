import {href,esc,icon,empty,toast} from "./components.js";
import {shell,heading,busy} from "./ui.js?v=reference-art";
import {store,api,initialize,showFailure,applySettings,errorText} from "./store.js";
const bilingual = (en, ar) =>
  `<span data-wusool-en="${esc(en)}" data-wusool-ar="${esc(ar)}">${esc(document.documentElement.lang === "ar" ? ar : en)}</span>`;

function renderHelp() {
  const B = bilingual;
  const actions = [
    ["support-request", "bi-headset", "Submit a support request", "إرسال طلب دعم", "Our team replies inside your account.", "يرد فريقنا داخل حسابك.", true],
    ["my-visits", "bi-calendar2-check", "My bookings & visits", "حجوزاتي وزياراتي", "Track, reschedule or cancel a visit.", "تتبّع زيارة أو أعد جدولتها أو ألغها."],
    ["recruitment", "bi-briefcase", "Jobs & applications", "الوظائف والطلبات", "Apply for jobs and follow your applications.", "قدّم على الوظائف وتابع طلباتك."],
    ["explore-places", "bi-map", "Explore the map", "استكشف الخريطة", "Find accessible branches near you.", "اعثر على فروع مهيأة بالقرب منك."],
    ["my-reviews", "bi-star", "My reviews", "تقييماتي", "See and edit the reviews you wrote.", "اعرض تقييماتك وعدّلها."],
    ["user-profile", "bi-person-gear", "Profile & settings", "الملف الشخصي والإعدادات", "Accessibility, favorites, language and theme.", "الوصول والمفضلة واللغة والمظهر."],
  ];
  const steps = [
    ["bi-search", "Find & book", "ابحث واحجز", "Choose the organization, branch, service and an available time.", "اختر المؤسسة والفرع والخدمة ووقتًا متاحًا."],
    ["bi-patch-check", "Approval", "الموافقة", "The organization confirms your booking; you get a notification.", "تؤكد المؤسسة حجزك ويصلك إشعار."],
    ["bi-signpost-split", "On your way", "في الطريق", "Tap “I'm on my way” and follow the route to the branch.", "اضغط «أنا في الطريق» واتبع المسار إلى الفرع."],
    ["bi-qr-code-scan", "Show your QR", "اعرض رمز QR", "Reception scans your Visit QR Pass to check you in.", "يمسح الاستقبال بطاقة الزيارة لتسجيل وصولك."],
    ["bi-stars", "AI indoor guide", "المرشد الذكي", "Take a photo inside and the AI tells you where to go.", "صوّر ما أمامك ويخبرك الذكاء الاصطناعي أين تتجه."],
  ];
  const faqs = [
    ["Why can't I see available times?", "لماذا لا تظهر أوقات متاحة؟", "Times appear only inside the branch working hours and capacity. If you need staff assistance, only slots with a free assistant are shown. Try another day or branch.", "تظهر الأوقات ضمن ساعات عمل الفرع وسعته فقط. إذا طلبت مساعدة موظف تظهر فقط الأوقات التي يتوفر فيها مساعد. جرّب يومًا أو فرعًا آخر."],
    ["Where is my QR pass?", "أين أجد بطاقة QR؟", "Open My Bookings, press Track Visit, then Visit QR Pass. It appears after the organization approves the booking.", "افتح حجوزاتي واضغط تتبع الزيارة ثم بطاقة الزيارة. تظهر بعد موافقة المؤسسة على الحجز."],
    ["How does the AI indoor guide work?", "كيف يعمل المرشد الذكي داخل الفرع؟", "After reception verifies your QR, open Track Visit and take a photo of what is in front of you. The on-site AI describes where you are and the next steps. Photos are not stored.", "بعد أن يتحقق الاستقبال من رمزك افتح تتبع الزيارة وصوّر ما أمامك. يصف الذكاء الاصطناعي المحلي مكانك والخطوات التالية. لا تُحفظ الصور."],
    ["How do I change the language or theme?", "كيف أغيّر اللغة أو المظهر؟", "Use the language button in the header, or open My Profile › Language & Appearance. Your choice is saved to your account.", "استخدم زر اللغة في الأعلى أو افتح الملف الشخصي › اللغة والمظهر. يُحفظ اختيارك في حسابك."],
    ["Can I reschedule or cancel?", "هل يمكنني تعديل الموعد أو إلغاؤه؟", "Yes. From My Bookings open the ••• menu on the booking card and choose Reschedule or Cancel.", "نعم. من حجوزاتي افتح قائمة ••• على بطاقة الحجز واختر تعديل الموعد أو الإلغاء."],
    ["What does the accessibility score mean?", "ماذا يعني تقييم إمكانية الوصول؟", "It is an AI estimate from the branch's published photos, not an on-site audit. Use it as a guide and check the visitor reviews.", "هو تقدير بالذكاء الاصطناعي من صور الفرع المنشورة وليس تدقيقًا ميدانيًا. استخدمه كدليل وراجع تقييمات الزوار."],
    ["Where are my notifications?", "أين الإشعارات؟", "Press the bell in the header to see booking and recruitment updates.", "اضغط الجرس في الأعلى لرؤية تحديثات الحجوزات والتوظيف."],
  ];
  shell(
    `
      ${heading(document.documentElement.lang === "ar" ? "المساعدة والدعم" : "Help & Support", document.documentElement.lang === "ar" ? "إجابات سريعة، خطوات واضحة، وفريق جاهز لمساعدتك." : "Quick answers, clear steps, and a team ready to help.", { art: "/migration/frontend/portal/reference-art/help-support.jpg" })}
      <div class="hp-page">
        <section class="hp-search panel">
          <div><h2>${B("How can we help?", "كيف نقدر نساعدك؟")}</h2><p>${B("Search the questions or jump straight to an action.", "ابحث في الأسئلة أو انتقل مباشرة إلى الإجراء.")}</p></div>
          <label class="hp-box"><i class="bi bi-search"></i><input type="search" id="hp-q" autocomplete="off" placeholder="${esc(document.documentElement.lang === "ar" ? "اكتب سؤالك… مثل QR أو موعد" : "Type a question… e.g. QR or appointment")}"></label>
        </section>

        <section class="hp-actions">${actions.map(([route, ic, en, ar, den, dar, main]) => `
          <a class="hp-action${main ? " main" : ""}" href="${href(route)}">
            <span class="hp-aico"><i class="bi ${ic}"></i></span>
            <span class="hp-atxt"><strong>${B(en, ar)}</strong><small>${B(den, dar)}</small></span>
            <i class="bi bi-arrow-right-short hp-go"></i>
          </a>`).join("")}
        </section>

        <section class="panel hp-steps">
          <h2>${B("How your visit works", "كيف تتم زيارتك")}</h2>
          <ol>${steps.map(([, en, ar, den, dar], i) => `
            <li><span class="hp-n">${i + 1}</span><img class="hp-step-art" src="/migration/frontend/portal/reference-art/help-step-${i + 1}.jpg" alt="" loading="lazy"><strong>${B(en, ar)}</strong><small>${B(den, dar)}</small></li>`).join("")}</ol>
        </section>

        <div class="hp-two">
          <section class="panel hp-faq">
            <h2>${B("Frequently asked questions", "الأسئلة الشائعة")}</h2>
            <div id="hp-faqs">${faqs.map(([qen, qar, aen, aar]) => `
              <details class="hp-q" data-text="${esc((qen + " " + qar + " " + aen + " " + aar).toLowerCase())}">
                <summary>${B(qen, qar)}<i class="bi bi-plus-lg"></i></summary>
                <p>${B(aen, aar)}</p>
              </details>`).join("")}</div>
            <p class="hp-none" hidden>${B("No matching question. Send us a support request.", "لا يوجد سؤال مطابق. أرسل لنا طلب دعم.")}</p>
          </section>
          <aside class="panel hp-contact">
            <img class="hp-contact-art" src="/migration/frontend/portal/reference-art/help-contact.jpg" alt="" loading="lazy">
            <h2>${B("Still need help?", "ما زلت بحاجة لمساعدة؟")}</h2>
            <p>${B("Send a request and our support team will answer inside your account. You can follow every update from the notifications bell.", "أرسل طلبًا وسيرد فريق الدعم داخل حسابك. تابع كل تحديث من جرس الإشعارات.")}</p>
            <a class="btn primary" href="${href("support-request")}"><i class="bi bi-send"></i> ${B("Submit support request", "إرسال طلب دعم")}</a>
            <ul><li><i class="bi bi-shield-lock"></i>${B("Your request stays private to you and the support team.", "طلبك خاص بك وبفريق الدعم فقط.")}</li>
            <li><i class="bi bi-universal-access"></i>${B("Tell us about any accessibility need.", "أخبرنا بأي احتياج للوصول.")}</li></ul>
          </aside>
        </div>
      </div>
    `,
    "help-support"
  );
  const q = document.querySelector("#hp-q");
  q?.addEventListener("input", () => {
    const v = q.value.trim().toLowerCase();
    let shown = 0;
    document.querySelectorAll(".hp-q").forEach((d) => {
      const hit = !v || d.dataset.text.includes(v);
      d.hidden = !hit; if (hit) shown++;
      if (v && hit) d.open = true;
    });
    document.querySelector(".hp-none").hidden = shown > 0;
  });
}

// ==================================================
// SUPPORT
// ==================================================

function renderSupport() {
  const B = bilingual, ar = document.documentElement.lang === "ar";
  shell(
    `
      ${heading(ar ? "طلب دعم" : "Support Request", ar ? "اكتب مشكلتك وسيتابعها فريق الدعم داخل حسابك." : "Describe the problem and our support team will follow up inside your account.")}
      <div class="sr-page">
        <form class="panel sr-form" id="support-form">
          <div class="ph-head"><span class="ph-ico"><i class="bi bi-headset"></i></span><div><h2>${B("How can we help?", "كيف نقدر نساعدك؟")}</h2><p>${B("The more detail you give, the faster we can solve it.", "كل ما كانت التفاصيل أوضح، كل ما حلّيناها أسرع.")}</p></div></div>
          <label class="field">${B("Subject", "الموضوع")}
            <input name="subject" required maxlength="120" placeholder="${esc(ar ? "مثال: ما بقدر أشوف أوقات متاحة" : "e.g. I can't see available times")}">
          </label>
          <label class="field">${B("Request details", "تفاصيل الطلب")}
            <textarea name="description" required maxlength="4000" rows="7" placeholder="${esc(ar ? "شو صار؟ وين؟ وشو جربت؟" : "What happened, where, and what did you try?")}"></textarea>
            <small class="wr-count"><span>0</span>/4000</small>
          </label>
          <div class="wr-submit"><a class="btn soft" href="${href("help-support")}">${B("Back to help", "الرجوع للمساعدة")}</a><button class="btn primary" type="submit"><i class="bi bi-send"></i> ${B("Submit request", "إرسال الطلب")}</button></div>
        </form>
        <aside class="panel sr-side">
          <h2>${B("What happens next", "شو بصير بعدها")}</h2>
          <ol class="sr-steps">
            <li><span class="hp-sico"><i class="bi bi-inbox"></i></span><div><strong>${B("We receive it", "نستلم طلبك")}</strong><small>${B("Your request gets a ticket number.", "طلبك بياخذ رقم تذكرة.")}</small></div></li>
            <li><span class="hp-sico"><i class="bi bi-person-check"></i></span><div><strong>${B("The right team answers", "الفريق المختص يرد")}</strong><small>${B("Admin support or the branch staff for booking issues.", "دعم الإدارة أو موظفي الفرع لمشاكل الحجز.")}</small></div></li>
            <li><span class="hp-sico"><i class="bi bi-bell"></i></span><div><strong>${B("You're notified", "بيوصلك إشعار")}</strong><small>${B("Follow every reply from the bell or your tickets.", "تابع كل رد من الجرس أو من تذاكرك.")}</small></div></li>
          </ol>
          <a class="btn soft sr-tickets" href="/user/html/my-tickets.html"><i class="bi bi-ticket-detailed"></i> ${B("View my tickets", "عرض تذاكري")}</a>
        </aside>
      </div>
    `,
    "help-support"
  );

  const form=document.getElementById("support-form"),command=document.getElementById("wusool-support-command");
  if(!command)throw Error("MVC support form is unavailable.");
  const counter=form.querySelector(".wr-count span"),details=form.elements.description;details.addEventListener("input",()=>counter.textContent=details.value.length);
  form.method="post";form.action="/user/support-request";form.append(command.content.cloneNode(true));
  if(form.elements.BookingId){const notice=document.createElement('p');notice.setAttribute('role','status');notice.textContent=document.documentElement.lang==='ar'?'طلب متعلق بحجزك وسيُشارك مع موظفي الفرع المخولين.':'Booking support will be shared with authorized staff of the booked branch.';form.prepend(notice);}
  form.onsubmit = async event => {
    event.preventDefault();
    if(!form.reportValidity())return;
    if (!(await WusoolDialog.confirm(document.documentElement.lang === "ar" ? "إرسال طلب الدعم هذا؟" : "Send this support request?", { variant: "confirm", title: document.documentElement.lang === "ar" ? "طلب دعم جديد" : "New support request", okText: document.documentElement.lang === "ar" ? "إرسال" : "Send" }))) return;
    busy(form.querySelector("button"),async()=>{
      const response=await fetch(form.action,{method:"POST",credentials:"same-origin",signal:AbortSignal.timeout(15000),body:new FormData(form),headers:{Accept:"text/html, application/problem+json"}});
      const text=await response.text();
      if(!response.ok){let error;try{error=JSON.parse(text);}catch{}throw Error(error?.message||error?.detail||"Support persistence is unconfirmed. Retry the same request.");}
      const destination=new URL(response.url),receipt=destination.searchParams.get("submitted"),documentResponse=new DOMParser().parseFromString(text,"text/html");
      if(!response.redirected||destination.origin!==location.origin||destination.pathname!=="/user/html/support-request.html"||!receipt||documentResponse.querySelector('meta[name="wusool-support-receipt"]')?.content!==receipt)throw Error("The server has not confirmed the saved request.");
      const next=documentResponse.getElementById("wusool-support-command")?.content;
      if(!next)throw Error("The next secure form is unavailable; reload before another request.");
      form.reset();for(const input of form.querySelectorAll('input[type="hidden"]'))input.remove();form.append(next.cloneNode(true));
      toast("Your support request has been submitted.");const inbox=document.createElement("a");inbox.href="/user/html/my-tickets.html?support="+encodeURIComponent(receipt);inbox.className="btn btn-primary mt-3";inbox.textContent=document.documentElement.lang==="ar"?"عرض طلب الدعم ومتابعته":"View and follow up this support ticket";form.after(inbox);
    });
  };
}


async function preferencesReady(){
 if(window.WusoolPreferences?.ready)return;
 await new Promise((resolve,reject)=>{
  const complete=()=>{document.removeEventListener('wusool:preferences',changed);resolve();};
  const changed=()=>requestAnimationFrame(()=>{
   if(window.WusoolPreferences?.ready)complete();
   else{document.removeEventListener('wusool:preferences',changed);reject(new Error('Preferences initialization unavailable.'));}
  });
  document.addEventListener('wusool:preferences',changed,{once:true});
  // Close the subscribe/check boundary without a timer or a new global API.
  queueMicrotask(()=>{if(window.WusoolPreferences?.ready)complete();});
 });
}

try{await initialize();await preferencesReady();applySettings();if(document.body.dataset.page==="support-request")renderSupport();else renderHelp();}catch(error){showFailure(error);}
