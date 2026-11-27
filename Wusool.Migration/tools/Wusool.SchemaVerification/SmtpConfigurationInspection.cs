using System.Reflection;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Configuration.UserSecrets;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Wusool.Infrastructure.Profiles;

internal static class SmtpConfigurationInspection
{
 const string SecretId="wusool-migration-foundation-web";
 static readonly string[] Names=["Host","Port","Username","Password","From","PublicOrigin"];
 static readonly string[] Keys=Names.Select(n=>"RegistrationEmail:"+n).Append("VisitorLoginIntegration:DataProtectionKeyPath").Append("VisitorLoginIntegration:DataProtectionApplicationName").Append("Authentication:EmailOtpEnabled").ToArray();
 static string Source(IConfigurationProvider provider)=>provider is JsonConfigurationProvider json?
  json.Source.FileProvider is PhysicalFileProvider physical&&physical.Root.TrimEnd(Path.DirectorySeparatorChar).EndsWith(SecretId,StringComparison.OrdinalIgnoreCase)?"UserSecrets:"+SecretId:"JSON:"+Path.GetFileName(json.Source.Path):provider.GetType().Name;
 static object Inspect(IConfigurationRoot root)=>new{
  providersLowToHigh=root.Providers.Select(p=>new{source=Source(p),presence=Keys.ToDictionary(k=>k,k=>p.TryGet(k,out var value)&&!string.IsNullOrWhiteSpace(value))}),
  resolved=Keys.ToDictionary(k=>k,k=>new{present=!string.IsNullOrWhiteSpace(root[k]),source=root.Providers.Reverse().Where(p=>p.TryGet(k,out _)).Select(Source).FirstOrDefault()}),
  smtpConfigured=new SmtpEmailTransport(root).IsConfigured,publicOriginValid=EmailPublicOrigin.Valid(root),emailCodeEnabled=root.GetValue<bool>("Authentication:EmailOtpEnabled")
 };
 public static void Run(){
  var directory=new DirectoryInfo(AppContext.BaseDirectory);while(directory!=null&&!File.Exists(Path.Combine(directory.FullName,"Wusool.slnx")))directory=directory.Parent;
  var content=Path.Combine(directory!.FullName,"src/Wusool.Web");var assembly=Assembly.LoadFrom(Path.Combine(content,"bin/Debug/net10.0/Wusool.Web.dll"));
  var web=WebApplication.CreateBuilder(new WebApplicationOptions{Args=[],EnvironmentName="Development",ContentRootPath=content,ApplicationName=assembly.GetName().Name});web.Logging.ClearProviders();
  // InitialAdmin has no UserSecretsId attribute and explicitly appends this store,
  // then environment variables. Reproduce the same precedence without bootstrap.
  var initializerAssembly=Assembly.LoadFrom(Path.Combine(directory.FullName,"tools/Wusool.InitialAdmin/bin/Debug/net10.0/Wusool.InitialAdmin.dll"));
  var initializer=WebApplication.CreateBuilder(new WebApplicationOptions{Args=[],EnvironmentName="Development",ContentRootPath=content,ApplicationName=initializerAssembly.GetName().Name});initializer.Logging.ClearProviders();initializer.Configuration.AddUserSecrets(SecretId).AddEnvironmentVariables();
  var persisted=new ConfigurationBuilder().AddUserSecrets(SecretId).Build();
  var result=new{readOnly=true,bootstrapExecuted=false,environmentSource="Development",webUserSecretsIdMatches=assembly.GetCustomAttribute<UserSecretsIdAttribute>()?.UserSecretsId==SecretId,
   processIdentityPresent=OperatingSystem.IsWindows()&&WindowsIdentity.GetCurrent().IsAuthenticated,
   identityMatchesEnvironment=OperatingSystem.IsWindows()&&WindowsIdentity.GetCurrent().Name.EndsWith("\\"+Environment.UserName,StringComparison.OrdinalIgnoreCase),
   web=Inspect(web.Configuration),initializer=Inspect(initializer.Configuration),resolvedInputsEqual=Keys.ToDictionary(k=>k,k=>web.Configuration[k]==initializer.Configuration[k]),
   persistedUserSecretsPresence=Keys.ToDictionary(k=>k,k=>!string.IsNullOrWhiteSpace(persisted[k])),
   environmentPresence=new[]{EnvironmentVariableTarget.Process,EnvironmentVariableTarget.User,EnvironmentVariableTarget.Machine}.ToDictionary(t=>t.ToString(),t=>Keys.ToDictionary(k=>k,k=>!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(k.Replace(":","__"),t))||!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(k,t))))
  };
  Console.WriteLine(JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
 }
}
