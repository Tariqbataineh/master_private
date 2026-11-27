WUSOOL ORGANIZATION BILLING — PREVIEW PATCH 01

Scope: ASP.NET Core organization HTML navigation only.

WHAT IT DOES
When OrganizationBillingGate:PreviewEnabled=true, an approved authenticated
organization without an active SQL-backed subscription is redirected from
/org/html/* business pages to /org/html/subscription-plans.html.
The five subscription/payment pages are exempt, avoiding redirect loops.
Organization approval checks run first. No database changes or migrations.
Default behavior is UNCHANGED (configuration flag absent/false).

WHAT IT DOES NOT DO
This is NOT a complete security gate. Alternate API routes (/api/...)
and /org/actions remain accessible unless already guarded by their own backend
subscription/entitlement authorization. Do NOT enable for production.
JoPACC Sandbox initiation/status are NOT payment settlement proof, so CliQ
activation has not been implemented. Stripe Sandbox existing billing unchanged.
No SQL migrations, new payment records, seed or cleanup.

HOW TO PREVIEW (AFTER REVIEW)
1. Back up original src/Wusool.Web/Configuration/OrganizationPortalHosting.cs
2. Extract patch ZIP to the project root (where src/ is located).
3. dotnet build .\src\Wusool.Web\Wusool.Web.csproj
4. For local testing only, set environment variable
   $env:OrganizationBillingGate__PreviewEnabled='true'
5. dotnet run --project .\src\Wusool.Web\Wusool.Web.csproj
6. Test approved organization without a subscription, and one with an active
   subscription. Ensure billing pages remain accessible in both cases.
7. Disable preview by removing the env var / setting it to false.

No local .NET SDK available in artifact environment: build/runtime unverified.
Do not enable until 403, redirect, authorized roles and provider failures are
verified in a safe test environment. Live Wusool_Dev remains untouched.
