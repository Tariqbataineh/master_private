using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Wusool.Web.Controllers.Api;

[ApiController, AllowAnonymous, EnableRateLimiting("site-chat")]
public sealed class SiteChatController : ControllerBase
{
    public sealed record Question(string? Message, string? Language);
    public sealed record Reply(string Message, string? Link = null, string? Label = null);

    // Public help only: no account data, mutations, or stored messages.
    [HttpPost("/api/site-chat"), IgnoreAntiforgeryToken, RequestSizeLimit(4096),
     ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<Reply> Answer(Question question)
    {
        var message = question.Message?.Trim();
        if (string.IsNullOrEmpty(message) || message.Length > 500)
            return BadRequest(new { error = "Enter a question of up to 500 characters." });
        return ReplyTo(message, question.Language == "ar" || Regex.IsMatch(message, @"[\u0600-\u06FF]"), User.IsInRole("User"));
    }

    public static Reply ReplyTo(string message, bool ar, bool visitorAccount)
    {
        var text = Regex.Replace(message.ToLowerInvariant(), @"[\u064B-\u065F\u0640]", "");
        text = text.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ى', 'ي');
        bool Mentions(params string[] terms) => terms.Any(term => text.Contains(term, StringComparison.Ordinal));
        Reply Say(string arabic, string english, string? link = null, string? arLabel = null, string? enLabel = null)
            => new(ar ? arabic : english, link, ar ? arLabel : enLabel);

        if (Mentions("اورنج", "orange", "الاكاديمية", "indoor", "مكتب المدير"))
            return Say("افتح دليل أكاديمية أورنج إربد واختر وجهتك ونوع المسار. لتحديد مكانك استخدم الكاميرا أو اختر معلماً تعرفه.",
                "Open the Orange Irbid guide, choose your destination and route type, and use the camera or select a known landmark.",
                "/visitor/html/academy-guide.html", "دليل أورنج", "Orange guide");
        if (Mentions("الغاء", "الغي", "تتبع", "حجوزاتي", "cancel", "track", "my booking"))
            return Say("من «زياراتي» افتح الزيارة المطلوبة. هناك تظهر حالتها والخيارات المتاحة لإدارتها.",
                "Open the visit in My Visits to see its status and available actions.",
                visitorAccount ? "/user/html/my-visits.html" : "/visitor/html/login.html", visitorAccount ? "زياراتي" : "تسجيل الدخول",
                visitorAccount ? "My Visits" : "Sign in");
        if (Mentions("تسجيل", "دخول", "كلمة السر", "كلمة المرور", "sign in", "log in", "password", "account"))
            return Say("افتح تسجيل الدخول. إذا نسيت كلمة المرور، استخدم خيار استعادتها من الصفحة.",
                "Open sign-in. If you forgot your password, use the recovery option on that page.",
                "/visitor/html/login.html", "تسجيل الدخول", "Sign in");
        if (Mentions("حجز", "موعد", "book", "appointment"))
            return Say("ابدأ بالبحث عن المكان أو الفرع. افتح الخدمة واختر الموعد من الخيارات المتاحة فيها.",
                "Find the place or branch, then open its service and choose from the available appointments.",
                "/visitor/html/accessibility-map.html", "خريطة الأماكن", "Find places");
        if (Mentions("خريطة", "اماكن", "امكانية الوصول", "كرسي", "فرع", "map", "place", "accessib", "wheelchair", "branch"))
            return Say("افتح خريطة الأماكن وابحث عن الفرع. صفحة الفرع تعرض معلومات الوصول المنشورة عنه.",
                "Find the branch on the accessibility map and open its page for the published accessibility information.",
                "/visitor/html/accessibility-map.html", "خريطة الأماكن", "Accessibility map");
        if (Mentions("دعم", "مشكلة", "تواصل", "support", "problem", "contact"))
            return Say("من مركز المساعدة تقدر تفتح طلب دعم. اكتب تفاصيل المشكلة هناك.",
                "Open Help and Support to submit a support request with the details of your issue.",
                visitorAccount ? "/user/html/help-support.html" : "/visitor/html/login.html",
                visitorAccount ? "المساعدة والدعم" : "تسجيل الدخول", visitorAccount ? "Help and Support" : "Sign in");
        return Say("بقدر أساعدك بخطوات الحجز، متابعة الزيارات، خريطة الأماكن، تسجيل الدخول أو دليل أورنج. عن أي موضوع بدك تسأل؟",
            "I can help with booking, visit tracking, finding accessible places, signing in, and the Orange guide. What would you like to do?");
    }
}
