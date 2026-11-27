using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

public sealed class DiscoveryFrontendController : Controller
{
    [AllowAnonymous, DiscoveryFrontendCsp(MapScript = true, MapFrame = true)]
    [HttpGet("/visitor/html/accessibility-map.html")]
    public Task<IActionResult> AccessibilityMap() => Render("visitor/html/accessibility-map.html");

    [AllowAnonymous, DiscoveryFrontendCsp(MapFrame = true)]
    [HttpGet("/visitor/html/place-details.html")]
    public Task<IActionResult> PlaceDetails() => Render("visitor/html/place-details.html");

    [AllowAnonymous, DiscoveryFrontendCsp]
    [HttpGet("/visitor/html/community-reviews.html")]
    public Task<IActionResult> CommunityReviews() => Render("visitor/html/community-reviews.html");

    private Task<IActionResult> Render(string page)=>Task.FromResult(PublicRazorPages.Render(this,"/"+page));
}
