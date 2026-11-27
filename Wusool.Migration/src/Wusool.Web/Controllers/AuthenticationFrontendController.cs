using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

// UI hosting only: these actions never authenticate, register or change cookies.
public sealed class AuthenticationFrontendController : Controller
{
    [AllowAnonymous, AuthenticationFrontendCsp, HttpGet("/account/forgot-password")]
    public IActionResult ForgotPassword()=>OrganizationRazorPages.Render(this,"/org/html/forgot-password.html");
    [AllowAnonymous, AuthenticationFrontendCsp, HttpGet("/account/reset-password")]
    public IActionResult ResetPassword()=>OrganizationRazorPages.Render(this,"/org/html/reset-password.html");
    [AllowAnonymous, AuthenticationFrontendCsp]
    [HttpGet("/visitor/html/login.html")]
    public Task<IActionResult> UserLogin() => Render("visitor/html/login.html");

    [AllowAnonymous, AuthenticationFrontendCsp(UserRegistration = true)]
    [HttpGet("/visitor/html/register.html")]
    public Task<IActionResult> UserRegister() => Render("visitor/html/register.html");
    [AllowAnonymous, HttpGet("/visitor/html/register")]
    public IActionResult UserRegisterCanonical()=>Redirect("/visitor/html/register.html"+Request.QueryString);

    [AllowAnonymous, AuthenticationFrontendCsp]
    [HttpGet("/org/html/organization-login.html")]
    public Task<IActionResult> OrganizationLogin() => Render("org/html/organization-login.html");

    [AllowAnonymous, AuthenticationFrontendCsp(OrganizationRegistration = true)]
    [HttpGet("/org/html/organization-register.html")]
    public Task<IActionResult> OrganizationRegister() => Render("org/html/organization-register.html");

    [AllowAnonymous, AuthenticationFrontendCsp]
    [HttpGet("/admin/html/admin-login.html")]
    public Task<IActionResult> AdminLogin() => Render("admin/html/admin-login.html");

    // Organization invitation activation (token is read client-side from the URL fragment).
    [AllowAnonymous, HttpGet("/org/activate-account.html"), ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public IActionResult ActivateOrganizationAccount() => View("~/Views/Organization/activate-account.cshtml");

    // Every authentication page is a compiled Razor view; no raw HTML is read from disk.
    private Task<IActionResult> Render(string page)
    {
        IActionResult result=page.StartsWith("visitor/html/",StringComparison.Ordinal)?PublicRazorPages.Render(this,"/"+page)
            :page=="admin/html/admin-login.html"?AdminRazorPages.Render(this,"/"+page)
            :page.StartsWith("org/html/",StringComparison.Ordinal)?OrganizationRazorPages.Render(this,"/"+page)
            :NotFound();
        return Task.FromResult(result);
    }
}
