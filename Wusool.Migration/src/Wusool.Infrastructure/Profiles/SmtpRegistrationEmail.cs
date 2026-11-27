using System.Net;
using System.Net.Mail;
using System.Text.Json;
using System.Text;
using Microsoft.Extensions.Configuration;
using Wusool.Application.Catalog;
using Wusool.Application.Profiles;

namespace Wusool.Infrastructure.Profiles;

public sealed class SmtpRegistrationEmail(IConfiguration configuration,ISmtpEmailTransport transport):IRegistrationEmail,IAccountEmail
{
    public bool IsConfigured=>EmailPublicOrigin.Valid(configuration)&&transport.IsConfigured;
    public Task SendResetAsync(string email,string userId,string token,CancellationToken ct)=>SendAsync(email,userId,token,true,ct);
    public Task SendOrganizationSetupAsync(string email,string userId,string token,CancellationToken ct)=>SendAsync(email,userId,token,true,ct,true);
    public Task SendAccountSetupAsync(string email,string userId,string token,CancellationToken ct)=>SendAsync(email,userId,token,true,ct,false,true);
    public Task SendConfirmationAsync(string email,string userId,string token,CancellationToken ct)=>SendAsync(email,userId,token,false,ct);
    private async Task SendAsync(string email,string userId,string token,bool reset,CancellationToken ct,bool organizationSetup=false,bool accountSetup=false)
    {
        if(!IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Verified email delivery is unavailable.");
        if(!SmtpEmailTransport.Mailbox(email))throw new ResourceFailure(400,"EMAIL_INVALID","One recipient mailbox is required.");
        var origin=new Uri(configuration["RegistrationEmail:PublicOrigin"]!);
        // Fragment credentials never enter HTTP access logs or Referer headers.
        object proof=organizationSetup?new{userId,token,organizationSetup=true}:accountSetup?new{userId,token,accountSetup=true}:(object)new{userId,token};
        var link=new Uri(origin,reset?"account/reset-password":"visitor/html/register.html").AbsoluteUri+(reset?"#reset=":"#confirm=")+Uri.EscapeDataString(JsonSerializer.Serialize(proof));
        using var message=new MailMessage(configuration["RegistrationEmail:From"]!,email,
            accountSetup?"Set your Wusool password / تعيين كلمة مرور حسابك في وصول":reset?"Reset your Wusool password / استعادة كلمة المرور":"Confirm your Wusool email / تأكيد البريد",
            (accountSetup?"A Wusool administrator created an account for you. Open this link to choose your own private password and activate it.":reset?"Open this link to choose a new password. If you did not request this, ignore it.":"Open this link and select Confirm email. Confirmation does not approve an organization.")+"\n\n"+link);
        message.SubjectEncoding=Encoding.UTF8;
        message.BodyEncoding=Encoding.UTF8;
        // A real anchor prevents mail clients from truncating the long fragment credential
        // during plain-text auto-link detection. Keep the plain-text alternative too.
        var instruction=accountSetup?"Choose your password":reset?"Choose a new password":"Confirm your email";
        var local=origin.IsLoopback?"<p>This development link works only on the computer running WUSOOL. Open it there while the application is running.</p>":"";
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Body,Encoding.UTF8,"text/plain"));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString("<!doctype html><html><body><p>"+instruction+" for WUSOOL.</p><p><a href=\""+WebUtility.HtmlEncode(link)+"\">"+instruction+"</a></p>"+local+"<p>If you did not request this message, ignore it.</p></body></html>",Encoding.UTF8,"text/html"));
        await transport.SendAsync(message,ct);
    }
}
