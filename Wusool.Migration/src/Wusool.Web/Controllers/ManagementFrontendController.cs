using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Configuration;

namespace Wusool.Web.Controllers;

public sealed class ManagementFrontendController:Controller
{
    private Task<IActionResult> Document(string file)=>Task.FromResult(DocumentResult(file));
    private IActionResult DocumentResult(string file){if(file is "admin-organizations.html" or "admin-audit-log.html" or "account-data-review.html")return AdminRazorPages.Render(this,"/admin/html/"+file);if(file is "branches.html" or "add-branch.html" or "edit-branch.html" or "branch-working-hours.html" or "notifications.html")return OrganizationRazorPages.Render(this,"/org/html/"+file);throw new InvalidOperationException("Unknown management document.");}

    [Authorize(Roles="Admin"),HttpGet("/admin/html/admin-organizations.html"),AuthenticationFrontendCsp(OrganizationRegistration=true),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> Organizations()=>Document("admin-organizations.html");
    [Authorize(Roles="Admin"),HttpGet("/admin/html/admin-audit-log.html"),AuthenticationFrontendCsp,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> Audit()=>Document("admin-audit-log.html");
    [Authorize(Roles="Admin"),HttpGet("/admin/html/account-data-review.html"),AuthenticationFrontendCsp,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> AccountReview()=>Document("account-data-review.html");
    [Authorize(Roles="Organization"),HttpGet("/org/html/branches.html"),AuthenticationFrontendCsp(OrganizationRegistration=true),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> Branches()=>Document("branches.html");
    [Authorize(Roles="Organization"),HttpGet("/org/html/add-branch.html"),AuthenticationFrontendCsp(OrganizationRegistration=true),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> AddBranch()=>Document("add-branch.html");
    [Authorize(Roles="Organization"),HttpGet("/org/html/edit-branch.html"),AuthenticationFrontendCsp(OrganizationRegistration=true),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> EditBranch()=>Document("edit-branch.html");
    [Authorize(Roles="Organization"),HttpGet("/org/html/branch-working-hours.html"),AuthenticationFrontendCsp,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> WorkingHours()=>Document("branch-working-hours.html");
    [Authorize(Roles="Organization"),HttpGet("/org/html/notifications.html"),AuthenticationFrontendCsp,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public Task<IActionResult> Notifications()=>Document("notifications.html");
}
