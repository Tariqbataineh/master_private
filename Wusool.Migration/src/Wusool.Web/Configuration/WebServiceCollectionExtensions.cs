using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wusool.Web.Authentication;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Security.Claims;

namespace Wusool.Web.Configuration;

public static class WebServiceCollectionExtensions
{
    public static IServiceCollection AddWebFoundation(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ServerAccountContext>();
        services.AddScoped<IAuthenticationTelemetry,AuthenticationTelemetry>();
        services.AddScoped<IAccountSessionRegistry, SqlAccountSessionRegistry>();
        services.AddScoped<AdminSecurity>();
        services.AddScoped<EmailOtp>();services.AddScoped<IEmailOtpSender,SmtpEmailOtpSender>();
        services.Replace(ServiceDescriptor.Scoped<IUserClaimsPrincipalFactory<IdentityUser>, ServerClaimsPrincipalFactory>());
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
            options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
            options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        }).AddIdentityCookies();

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "__Host-Wusool.Auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.SlidingExpiration = false;
            // Preserve the hosted frontend URL and returnTo contract.
            options.LoginPath = "/visitor/html/login.html";
            options.ReturnUrlParameter = "returnTo";
            options.Events.OnRedirectToLogin = context =>
            {
                if ((context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/user/actions") || context.Request.Path.StartsWithSegments("/org/actions") || context.Request.Path.StartsWithSegments("/admin/actions") || context.Request.Path.StartsWithSegments("/org/onboarding")))
                    return ApiProblems.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized);
                var managementLogin=ManagementFrontendHosting.LoginFor(context.Request.Path.Value??"")??CompleteFrontendHosting.LoginFor(context.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>(),context.Request.Path.Value??"");
                if(managementLogin is not null)
                {context.Response.Redirect(managementLogin+"?returnTo="+Uri.EscapeDataString(context.Request.Path+context.Request.QueryString));return Task.CompletedTask;}
                context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
                ApiProblems.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden);
            options.Events.OnSigningIn = BoundAccountSession.SignIn;
            options.Events.OnSigningOut = BoundAccountSession.SignOut;
            options.Events.OnValidatePrincipal = async context =>
            {
                if (context.Principal?.Identity?.IsAuthenticated != true) return;
                // Static files carry no user data: skip the live database re-validation for them only.
                // Pages and every API/action request still run the full check below.
                if (StaticAssetPerformance.IsStaticAsset(context.HttpContext.Request)) return;
                // Legacy/unbound cookies are rejected: a fresh authenticated login is required.
                if(!await BoundAccountSession.Validate(context)){context.RejectPrincipal();return;}
                var sessionClaims=context.Principal.FindAll(BoundAccountSession.IdClaim).Concat(context.Principal.FindAll(BoundAccountSession.HandleClaim)).ToArray();
                var users = context.HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>();
                var user = await users.GetUserAsync(context.Principal);
                var accounts = context.HttpContext.RequestServices.GetRequiredService<ServerAccountContext>();
                // During ticket validation HttpContext.User has not yet been set.
                // Use only the protected ticket's single portal claim, then validate
                // it against live Identity/membership before renewing the principal.
                var portals=context.Principal.FindAll(ClaimTypes.Role).Select(c=>c.Value).ToArray();
                var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
                if (user is null || portals.Length!=1 || await accounts.ReadAsync(user,portals[0]) is null ||
                    (EmailOtpPolicy.RequireAtSignIn(configuration) && (EmailOtpPolicy.Enabled(configuration) ? !context.Principal.HasClaim("amr","email_otp") : users.SupportsUserTwoFactor && await users.GetTwoFactorEnabledAsync(user) && !context.Principal.HasClaim("amr","mfa"))))
                {
                    context.RejectPrincipal();
                    if (!context.HttpContext.RequestAborted.IsCancellationRequested)
                        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                    return;
                }
                var mfaClaims=context.Principal.FindAll("amr").Where(c=>c.Value is "mfa" or "email_otp").ToArray();
                try
                {
                    await SecurityStampValidator.ValidatePrincipalAsync(context);
                }
                catch (ServerAccountContextRejectedException)
                {
                    context.RejectPrincipal();
                    if (!context.HttpContext.RequestAborted.IsCancellationRequested)
                        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                    return;
                }
                if(context.Principal?.Identity is ClaimsIdentity renewed&&renewed.IsAuthenticated){
                    foreach(var old in renewed.FindAll(BoundAccountSession.IdClaim).Concat(renewed.FindAll(BoundAccountSession.HandleClaim)).ToArray())renewed.RemoveClaim(old);
                    renewed.AddClaims(sessionClaims);
                    foreach(var old in renewed.FindAll("amr").ToArray())renewed.RemoveClaim(old);
                    renewed.AddClaims(mfaClaims);
                }
            };
        });

        // Authentication by default; final roles/resource policies remain unimplemented.
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().Build();
        });
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-Wusool.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddControllersWithViews(options =>
            {options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());options.Filters.Add(new AdminPermissionFilter());options.Conventions.Add(new AdminMvcRoutes());});
        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory = context =>
            {
                var problem = new ValidationProblemDetails(context.ModelState)
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Validation failed."
                };
                problem.Extensions["code"] = "VALIDATION_ERROR";
                problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                return new BadRequestObjectResult(problem)
                {
                    ContentTypes = { "application/problem+json" }
                };
            };
        });
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var status = context.ProblemDetails.Status ?? StatusCodes.Status500InternalServerError;
            context.ProblemDetails.Extensions.TryAdd("code", ApiProblems.Code(status));
            context.ProblemDetails.Extensions.TryAdd("traceId", context.HttpContext.TraceIdentifier);
        });
        services.AddHealthChecks(); // Liveness only, without SQL connection or readiness claim.
        return services;
    }
}

