using System.Security.Claims;
using System.Text.Json;
using System.Data.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
namespace Wusool.Web.Controllers.OrganizationPortal;
using Wusool.Web.Controllers.Api;
[Authorize(Roles="Organization"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class OrganizationPortalController(IOrganizationPortal service):OrganizationMvcController
{
 [HttpGet("/org/actions/organizations/me/media-library")]
 public Task<IActionResult> MediaLibrary(CancellationToken ct)=>Run(()=>service.MediaLibraryAsync(Owner,ct));
 [HttpGet("/org/actions/organizations/me/notification-preferences")]
 public Task<IActionResult> FeedPreferences(CancellationToken ct)=>Run(()=>service.FeedPreferencesAsync(Owner,ct));
 [HttpPost("/org/actions/organizations/me/notification-preferences/save"),RequestSizeLimit(4096)]
 public Task<IActionResult> SaveFeedPreferences([FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.SaveFeedPreferencesAsync(Owner,Expected(),ManagementController.Input<OrganizationFeedPreferences>(body),ct));
 [HttpGet("/org/actions/organizations/me/recruitment/applications/{id:guid}/interview-options")]
 public Task<IActionResult> InterviewOptions(Guid id,CancellationToken ct)=>Run(()=>service.InterviewOptionsAsync(Owner,id,ct));
 [HttpPost("/org/actions/organizations/me/recruitment/applications/{id:guid}/interviews"),RequestSizeLimit(16384)]
 public Task<IActionResult> Invite(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.ScheduleInterviewAsync(Owner,id,null,Expected(),ManagementController.Input<InterviewScheduleInput>(body),ct));
 [HttpPost("/org/actions/organizations/me/recruitment/applications/{application:guid}/interviews/{id:guid}/schedule"),RequestSizeLimit(16384)]
 public Task<IActionResult> RescheduleInterview(Guid application,Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.ScheduleInterviewAsync(Owner,application,id,Expected(),ManagementController.Input<InterviewScheduleInput>(body),ct));
 [HttpGet("/org/actions/organizations/me/subscription-overview")]
 public Task<IActionResult> SubscriptionOverview(CancellationToken ct)=>Run(()=>service.SubscriptionOverviewAsync(Owner,ct));
 [HttpPost("/org/actions/organizations/me/recruitment/applications/{id:guid}/employment-schedule"),RequestSizeLimit(16384)]
 public Task<IActionResult> EmploymentSchedule(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.ScheduleEmploymentAsync(Owner,id,Expected(),ManagementController.Input<EmploymentScheduleInput>(body),ct));
 async Task<IActionResult> Run(Func<Task<object>> action){try{if(Request.Query.Count!=0)throw new ResourceFailure(400,"VALIDATION_ERROR","No organization/owner selectors accepted.");return Ok(await action());}catch(ResourceFailure e){var p=new ProblemDetails{Status=e.Status,Title="Organization operation failed.",Detail=e.Message};p.Extensions["code"]=e.Code;return StatusCode(e.Status,p);}catch(DbUpdateConcurrencyException){return Problem(statusCode:412,title:"Resource changed; reload.");}catch(Exception e)when(e is DbException or DbUpdateException){return Problem(statusCode:503,title:"SQL storage unavailable; operation is not confirmed.");}}
 [HttpGet("/api/organizations/me/portal/dashboard"),HttpGet("/org/actions/organizations/me/portal/dashboard")]public Task<IActionResult> Dashboard(CancellationToken ct)=>Run(()=>service.DashboardAsync(Owner,ct));
 [HttpGet("/api/organizations/me/portal/reviews"),HttpGet("/org/actions/organizations/me/portal/reviews")]public Task<IActionResult> Reviews(CancellationToken ct)=>Run(()=>service.ReviewsAsync(Owner,ct));
 [HttpGet("/api/organizations/me/support-requests"),HttpGet("/org/actions/organizations/me/support-requests")]public Task<IActionResult> Support(CancellationToken ct)=>Run(()=>service.SupportAsync(Owner,ct));
 [HttpPost("/api/organizations/me/support-requests"),HttpPost("/org/actions/organizations/me/support-requests"),RequestSizeLimit(16384)]public Task<IActionResult> CreateSupport([FromBody]JsonElement body,CancellationToken ct)=>Run(()=>{if(!Guid.TryParseExact(Request.Headers["Idempotency-Key"].ToString(),"D",out var key))throw new ResourceFailure(400,"VALIDATION_ERROR","Retry key required.");return service.CreateSupportAsync(Owner,key,ManagementController.Input<OrganizationSupportInput>(body),ct);});
 [HttpGet("/api/organizations/me/recruitment/{kind}"),HttpGet("/org/actions/organizations/me/recruitment/{kind}")]public Task<IActionResult> Recruitment(string kind,CancellationToken ct)=>Run(()=>service.RecruitmentAsync(Owner,kind,ct));
 [HttpPost("/api/organizations/me/recruitment/vacancies"),HttpPost("/org/actions/organizations/me/recruitment/vacancies"),RequestSizeLimit(65536)]public Task<IActionResult> CreateVacancy([FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.SaveVacancyAsync(Owner,null,null,ManagementController.Input<OrganizationVacancyInput>(body),ct));
 [HttpPatch("/api/organizations/me/recruitment/vacancies/{id:guid}"),HttpPost("/org/actions/organizations/me/recruitment/vacancies/{id:guid}/edit"),RequestSizeLimit(65536)]public Task<IActionResult> EditVacancy(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.SaveVacancyAsync(Owner,id,Expected(),ManagementController.Input<OrganizationVacancyInput>(body),ct));
 private sealed record ActionInput(string Action);
 [HttpPost("/api/organizations/me/recruitment/vacancies/{id:guid}/actions"),HttpPost("/org/actions/organizations/me/recruitment/vacancies/{id:guid}/actions")]public Task<IActionResult> Action(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.VacancyActionAsync(Owner,id,Expected(),ManagementController.Input<ActionInput>(body).Action,ct));
 [HttpGet("/api/organizations/me/settings"),HttpGet("/org/actions/organizations/me/settings")]public Task<IActionResult> Settings(CancellationToken ct)=>Run(()=>service.SettingsAsync(Owner,ct));
 [HttpPatch("/api/organizations/me/settings"),HttpPost("/org/actions/organizations/me/settings/edit"),RequestSizeLimit(32768)]public Task<IActionResult> SettingsSave([FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.SaveSettingsAsync(Owner,Expected(),ManagementController.Input<OrganizationSettingsInput>(body),ct));
 [HttpPost("/api/organizations/me/recruitment/applications/{id:guid}/decision"),HttpPost("/org/actions/organizations/me/recruitment/applications/{id:guid}/decision"),RequestSizeLimit(16384)]public Task<IActionResult> Decision(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.DecideApplicationAsync(Owner,id,Expected(),ManagementController.Input<ApplicationDecisionInput>(body),ct));
 private sealed record OfferInput(string Terms);
 [HttpPost("/api/organizations/me/recruitment/applications/{id:guid}/offer"),HttpPost("/org/actions/organizations/me/recruitment/applications/{id:guid}/offer"),RequestSizeLimit(16384)]public Task<IActionResult> Offer(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.IssueOfferAsync(Owner,id,Expected(),ManagementController.Input<OfferInput>(body).Terms,ct));
 [HttpPost("/api/organizations/me/recruitment/applications/{id:guid}/exams"),HttpPost("/org/actions/organizations/me/recruitment/applications/{id:guid}/exams"),RequestSizeLimit(524288)]public Task<IActionResult> Exam(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.CreateExamAsync(Owner,id,Expected(),ManagementController.Input<OrganizationExamInput>(body),ct));
 [HttpPost("/api/organizations/me/recruitment/exams/{id:guid}/review"),HttpPost("/org/actions/organizations/me/recruitment/exams/{id:guid}/review")]public Task<IActionResult> Review(Guid id,CancellationToken ct)=>Run(()=>service.ReviewExamAsync(Owner,id,Expected(),null,ct));
 private sealed record VisibilityInput(bool Visible);
 [HttpPost("/api/organizations/me/recruitment/exams/{id:guid}/visibility"),HttpPost("/org/actions/organizations/me/recruitment/exams/{id:guid}/visibility")]public Task<IActionResult> Visibility(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.ReviewExamAsync(Owner,id,Expected(),ManagementController.Input<VisibilityInput>(body).Visible,ct));
 [HttpGet("/api/organizations/me/history"),HttpGet("/org/actions/organizations/me/history")]public Task<IActionResult> History(CancellationToken ct)=>Run(()=>service.HistoryAsync(Owner,ct));
 [HttpPost("/api/organizations/me/recruitment/interviews/{id:guid}/actions"),HttpPost("/org/actions/organizations/me/recruitment/interviews/{id:guid}/actions"),RequestSizeLimit(32768)]public Task<IActionResult> Interview(Guid id,[FromBody]JsonElement body,CancellationToken ct)=>Run(()=>service.InterviewActionAsync(Owner,id,Expected(),ManagementController.Input<InterviewOutcomeInput>(body),ct));
 [HttpPost("/api/organizations/me/recruitment/applications/{id:guid}/employment-start"),HttpPost("/org/actions/organizations/me/recruitment/applications/{id:guid}/employment-start")]public Task<IActionResult> Employment(Guid id,CancellationToken ct)=>Run(()=>service.ConfirmEmploymentAsync(Owner,id,Expected(),ct));
}
