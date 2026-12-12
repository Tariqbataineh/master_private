using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;
using Wusool.Web.Models.PublicPages;
namespace Wusool.Web.Controllers;
public sealed class PublicController : Controller
{
    [AllowAnonymous, PublicHomeCsp, HttpGet("/visitor/html/home.html")]
    public IActionResult HomePage() => PublicRazorPages.Render(this, "/visitor/html/home.html");

    [AllowAnonymous, HttpGet("/visitor/html/video.html")]
    public IActionResult VideoPage() => InformationPage("video");

    [AllowAnonymous, HttpGet("/visitor/html/overview.html")]
    public IActionResult OverviewPage() => InformationPage("overview");

    [AllowAnonymous, HttpGet("/visitor/html/contact.html")]
    public IActionResult ContactPage() => InformationPage("contact");

    [AllowAnonymous]
    [HttpGet("/visitor/html/ai-assistant.html")]
    [HttpGet("/visitor/html/smart-guidance.html")]
    [HttpGet("/visitor/html/ai-accessibility-report.html")]
    public IActionResult RemovedPublicAiPage() => NotFound();

    private IActionResult InformationPage(string page) =>
        View("~/Views/Public/Information.cshtml",
            new PublicPageViewModel($"/visitor/html/{page}.html", false, false, false, "/visitor/html/home.html"));
}
