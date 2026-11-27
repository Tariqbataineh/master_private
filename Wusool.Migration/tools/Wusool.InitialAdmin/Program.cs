using Wusool.InitialAdmin;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wusool.Application.Catalog;
using Wusool.Infrastructure;
using Wusool.Infrastructure.Persistence;
using Wusool.Infrastructure.Profiles;
using Wusool.Web.Configuration;

// No web listener, startup seed, HTTP bootstrap, command-line credentials or automatic activation.
if(args.Length!=1||args[0] is not("check" or "begin" or "enroll" or "activate" or "request-authenticator-rotation" or "rotate-authenticator" or "provision-user-role" or "provision-organization-role" or "resend-user-confirmation"))throw new ArgumentException("Usage: check|begin|enroll|activate|request-authenticator-rotation|rotate-authenticator|provision-user-role|provision-organization-role|resend-user-confirmation. Owner secrets are entered privately in a local terminal only.");
var directory=new DirectoryInfo(AppContext.BaseDirectory);while(directory!=null&&!File.Exists(Path.Combine(directory.FullName,"Wusool.slnx")))directory=directory.Parent;
var builder=WebApplication.CreateBuilder(new WebApplicationOptions{Args=[],EnvironmentName="Development",ContentRootPath=Path.Combine(directory!.FullName,"src/Wusool.Web")});builder.Logging.ClearProviders();builder.Configuration.AddUserSecrets("wusool-migration-foundation-web").AddEnvironmentVariables();builder.Services.AddInfrastructure(builder.Configuration);builder.Services.AddVisitorLoginIntegration();
builder.Services.AddScoped<InitialAdminInitialization>();await using var services=builder.Services.BuildServiceProvider();using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<WusoolDbContext>();
var target=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(db.Database.GetConnectionString());if(!target.IntegratedSecurity||target.InitialCatalog!="Wusool_Dev"||!new[]{".","localhost","DESKTOP-D59CRII","(local)"}.Contains(target.DataSource,StringComparer.OrdinalIgnoreCase))throw new InvalidOperationException("Exact local Windows-authenticated Wusool_Dev connection required.");
await db.Database.OpenConnectionAsync();await using(var cmd=db.Database.GetDbConnection().CreateCommand()){cmd.CommandText="SELECT CASE WHEN DB_NAME()='Wusool_Dev' AND CONVERT(nvarchar(128),SERVERPROPERTY('MachineName'))='DESKTOP-D59CRII' AND SERVERPROPERTY('InstanceName') IS NULL AND (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0)=136 THEN 1 ELSE 0 END";if(Convert.ToInt32(await cmd.ExecuteScalarAsync())!=1)throw new InvalidOperationException("Exact 136-table development SQL target required.");}
if(!db.Uses136Compatibility||!db.Database.IsSqlServer()||(await db.Database.GetPendingMigrationsAsync()).Any()||(await db.Database.GetAppliedMigrationsAsync()).Count()!=24)throw new InvalidOperationException("Existing SQL compatibility/schema prerequisite failed.");
var smtp=scope.ServiceProvider.GetRequiredService<ISmtpEmailTransport>();var pilot=services.GetRequiredService<VisitorLoginIntegration>();var initializer=scope.ServiceProvider.GetRequiredService<InitialAdminInitialization>();
if(args[0]=="check"){
 var keyRoundTrip=false;var existingKeyCompatibility=false;
 if(pilot.KeyPath!=null){pilot.VerifyKeyDirectory();var protector=services.GetRequiredService<IDataProtectionProvider>().CreateProtector("Wusool.KeyStorage.Readiness.v1");const string probe="nonsecret-storage-readiness";var protectedProbe=protector.Protect(probe);keyRoundTrip=protector.Unprotect(protectedProbe)==probe;
  var oldDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ASP.NET","DataProtection-Keys");
  if(Directory.Exists(oldDirectory)){var oldProvider=DataProtectionProvider.Create(new DirectoryInfo(oldDirectory),options=>options.SetApplicationName(pilot.ExistingApplicationName??VisitorLoginIntegration.ApplicationName));var oldProtector=oldProvider.CreateProtector("Wusool.KeyStorage.Readiness.v1");try{existingKeyCompatibility=protector.Unprotect(oldProtector.Protect(probe))==probe&&oldProtector.Unprotect(protectedProbe)==probe;}catch(System.Security.Cryptography.CryptographicException){existingKeyCompatibility=false;}}
 }
 Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{database="Wusool_Dev",tables=136,smtpConfigured=smtp.IsConfigured,publicOriginValid=EmailPublicOrigin.Valid(builder.Configuration),explicitProtectedKeysConfigured=pilot.KeyPath!=null,keyRoundTrip,existingKeyCompatibility,users=await db.Users.CountAsync(),roles=await db.Roles.CountAsync(),initializationMarkerPresent=await db.Set<Wusool.Domain.Schema.Administration.PlatformSetting>().AnyAsync(s=>s.Key==InitialAdminInitialization.MarkerKey),databaseWritesPerformed=false}));return;
}
if(args[0] is "provision-user-role" or "provision-organization-role"){
 var roleName=args[0]=="provision-user-role"?"User":"Organization";
 await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
 var marker=await db.Set<Wusool.Domain.Schema.Administration.PlatformSetting>().AsNoTracking().SingleOrDefaultAsync(s=>s.Key==InitialAdminInitialization.MarkerKey);
 var state=marker==null?null:System.Text.Json.JsonSerializer.Deserialize<InitialAdminInitialization.State>(marker.Value);
 var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();var actor=state==null?null:await users.FindByIdAsync(state.UserId);
 if(state?.Phase!="activated"||state.Email!=InitialAdminInitialization.Email||actor==null||!actor.EmailConfirmed||!await users.GetTwoFactorEnabledAsync(actor)||!await users.IsInRoleAsync(actor,"Admin")||await users.IsLockedOutAsync(actor)||await db.AccountSecurityStates.AnyAsync(s=>s.UserId==actor.Id&&s.DisabledAt!=null))throw new InvalidOperationException("Existing approved active MFA Admin initialization required.");
 var created=false;if(!await roles.RoleExistsAsync(roleName)){var result=await roles.CreateAsync(new IdentityRole(roleName));if(!result.Succeeded)throw new InvalidOperationException("Identity role creation rejected.");db.Add(new Wusool.Domain.Communication.AuditEvent{Id=Guid.NewGuid(),ActorId=actor.Id,Action="operator-provision-"+roleName.ToLowerInvariant()+"-role",ResourceType="identity-role",ResourceId=(await roles.FindByNameAsync(roleName))!.Id,Reason="Explicit owner instruction: provision only the requested missing registration role. Local Windows operator execution.",OccurredAt=DateTimeOffset.UtcNow});await db.SaveChangesAsync();created=true;}
 await tx.CommitAsync();Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{role=roleName,created,accountsCreated=0,permissionsGranted=0,schemaChanged=false}));return;
}
if(args[0]=="resend-user-confirmation"){
 var address=Environment.GetEnvironmentVariable("WUSOOL_CONFIRMATION_EMAIL");
 if(!SmtpEmailTransport.Mailbox(address))throw new InvalidOperationException("Set the explicitly approved recipient in WUSOOL_CONFIRMATION_EMAIL.");
 if(pilot.KeyPath==null)throw new InvalidOperationException("Verified persistent Data Protection storage required.");pilot.VerifyKeyDirectory();
 var users=scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();var user=await users.FindByEmailAsync(address!);
 if(user==null||user.EmailConfirmed||(await users.GetRolesAsync(user)).Count!=0||!await db.Set<Wusool.Domain.Profiles.UserRegistration>().AnyAsync(r=>r.UserId==user.Id&&r.ConfirmedAt==null))throw new InvalidOperationException("Existing role-less pending User registration required. No message sent.");
 var sender=scope.ServiceProvider.GetRequiredService<Wusool.Application.Profiles.IRegistrationEmail>();
 await sender.SendConfirmationAsync(user.Email!,user.Id,await users.GenerateEmailConfirmationTokenAsync(user),default);
 Console.WriteLine("Fresh confirmation accepted by real SMTP. Inbox receipt and owner confirmation remain required. No token displayed; no account activated.");return;
}
if(Console.IsInputRedirected||Console.IsOutputRedirected||Console.IsErrorRedirected)throw new InvalidOperationException("Private interactive owner terminal required; no redirected credential input/output.");
if(pilot.KeyPath==null)throw new InvalidOperationException("Configure the existing verified DPAPI-protected persistent key directory before issuing tokens.");pilot.VerifyKeyDirectory();
string Secret(string label){Console.Write(label);var value=new System.Text.StringBuilder();while(true){var key=Console.ReadKey(true);if(key.Key==ConsoleKey.Enter){Console.WriteLine();return value.ToString();}if(key.Key==ConsoleKey.Backspace){if(value.Length>0)value.Length--;continue;}if(!char.IsControl(key.KeyChar)&&value.Length<8192)value.Append(key.KeyChar);}}
try{
 if(args[0]=="request-authenticator-rotation"){await initializer.RequestAuthenticatorRotation(Secret("Your existing private password: "),default);Console.WriteLine("SMTP accepted a rotation-specific verification message. Run rotate-authenticator privately after receiving it.");}
 else if(args[0]=="rotate-authenticator"){
  var key=await initializer.RotatePendingAuthenticator(Secret("Your existing private password: "),Secret("Rotation token from your real email: "),default);
  PrivateEnrollmentKey.Show(key);
  Console.WriteLine("Pending authenticator rotated. Old codes and rotation token are invalid. Password and identity preserved; no permissions activated. Run activate privately with the new authenticator code.");
 }
 else if(args[0]=="begin"){Console.WriteLine("Approved identity: "+InitialAdminInitialization.Email+". Exact six permissions only. Enter operator approval reference:");var approval=Console.ReadLine()??"";await initializer.Begin(approval,default);Console.WriteLine("SMTP accepted the verification message; inbox receipt is not yet verified. Run enroll privately.");}
 else if(args[0]=="enroll"){
  Console.Write("First enrollment or resume? Enter first/resume: ");var mode=Console.ReadLine();string key;
  if(mode=="first"){var token=Secret("Token from your real email: ");var password=Secret("Choose private password: ");if(password!=Secret("Repeat private password: "))throw new InvalidOperationException("Passwords differ.");key=await initializer.VerifyAndPrepare(token,password,default);}
  else if(mode=="resume")key=await initializer.ResumeEnrollment(Secret("Your private password: "),default);else throw new InvalidOperationException("Choose first or resume.");
  PrivateEnrollmentKey.Show(key);Console.WriteLine("Private setup-key screen closed. Run activate privately with the code from the WUSOOL authenticator entry.");
 }else{await initializer.Activate(Secret("Your private password: "),Secret("Code from your authenticator: "),default);Console.WriteLine("Initial Admin activated. Bootstrap is permanently closed by its SQL marker. Sign in through the normal MFA login.");}
}catch(ResourceFailure e){Console.Error.WriteLine(e.Code+": "+e.Message);Environment.ExitCode=1;}

