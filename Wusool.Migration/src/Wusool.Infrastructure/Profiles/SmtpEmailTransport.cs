using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using Wusool.Application.Catalog;

namespace Wusool.Infrastructure.Profiles;

public interface ISmtpEmailTransport
{
 bool IsConfigured { get; }
 Task SendAsync(MailMessage message,CancellationToken ct);
}

// STARTTLS is mandatory. Platform certificate/hostname validation remains enabled.
// Neither configuration nor exceptions containing provider details are logged.
public sealed class SmtpEmailTransport(IConfiguration config):ISmtpEmailTransport
{
 public static bool Mailbox(string? value)=>!string.IsNullOrWhiteSpace(value)&&value.Length<=254&&!value.Any(char.IsControl)&&MailAddress.TryCreate(value,out var address)&&address.Address==value.Trim();
 public bool IsConfigured=>!string.IsNullOrWhiteSpace(config["RegistrationEmail:Host"])&&!config["RegistrationEmail:Host"]!.Any(char.IsWhiteSpace)&&
  int.TryParse(config["RegistrationEmail:Port"],out var port)&&port is >0 and <=65535 and not 465&&
  !string.IsNullOrWhiteSpace(config["RegistrationEmail:Username"])&&!string.IsNullOrWhiteSpace(config["RegistrationEmail:Password"])&&Mailbox(config["RegistrationEmail:From"]);
 public async Task SendAsync(MailMessage message,CancellationToken ct)
 {
  if(!IsConfigured)throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","Authenticated STARTTLS email delivery is not configured.");
  // One intended mailbox per send; never allow recipient lists or header injection.
  if(message.To.Count!=1||message.CC.Count!=0||message.Bcc.Count!=0||!Mailbox(message.To[0].Address)||message.From?.Address!=config["RegistrationEmail:From"]?.Trim())throw new ResourceFailure(400,"EMAIL_INVALID","A single intended recipient and configured sender are required.");
  EmailBranding.AddTextFallback(message);
  using var client=new SmtpClient(config["RegistrationEmail:Host"]!,int.Parse(config["RegistrationEmail:Port"]!)){
   EnableSsl=true,UseDefaultCredentials=false,DeliveryMethod=SmtpDeliveryMethod.Network,
   Credentials=new NetworkCredential(config["RegistrationEmail:Username"],config["RegistrationEmail:Password"])
  };
  using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);limit.CancelAfter(TimeSpan.FromSeconds(30));
  try{await client.SendMailAsync(message,limit.Token);}
  catch(Exception e)when(e is SmtpException or OperationCanceledException or System.IO.IOException){throw new ResourceFailure(503,"EMAIL_UNAVAILABLE","SMTP acceptance was not confirmed. Inbox delivery is not claimed; no automatic resend was attempted.");}
 }
}

public static class EmailPublicOrigin
{
 public static bool Valid(IConfiguration config)=>Uri.TryCreate(config["RegistrationEmail:PublicOrigin"],UriKind.Absolute,out var origin)&&origin.Scheme=="https"&&origin.AbsolutePath=="/"&&string.IsNullOrEmpty(origin.Query)&&string.IsNullOrEmpty(origin.Fragment)&&string.IsNullOrEmpty(origin.UserInfo);
}
