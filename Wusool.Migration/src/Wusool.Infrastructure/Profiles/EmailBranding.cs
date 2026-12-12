using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace Wusool.Infrastructure.Profiles;

internal static class EmailBranding
{
    private const string ContentId = "wusool-official-logo";
    private const string Logo = """<img src="cid:wusool-official-logo" width="150" alt="وصول | Wusool" style="display:block;margin-bottom:20px;background-color:#f0fbf6">""";

    internal static void AddHtml(MailMessage message, string document)
    {
        var body = document.IndexOf("<body>", StringComparison.OrdinalIgnoreCase);
        var html = body >= 0 ? document.Insert(body + "<body>".Length, Logo) : Logo + document;
        var logo = typeof(EmailBranding).Assembly.GetManifestResourceStream("Wusool.OfficialEmailLogo")
            ?? throw new InvalidOperationException("The official email logo resource is unavailable.");
        var resource = new LinkedResource(logo, MediaTypeNames.Image.Png)
        {
            ContentId = ContentId,
            TransferEncoding = TransferEncoding.Base64
        };
        var view = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html);
        view.LinkedResources.Add(resource);
        message.AlternateViews.Add(view);
    }

    internal static void AddTextFallback(MailMessage message)
    {
        if (message.IsBodyHtml || message.AlternateViews.Any(view => view.ContentType.MediaType == MediaTypeNames.Text.Html))
            return;
        if (!message.AlternateViews.Any(view => view.ContentType.MediaType == MediaTypeNames.Text.Plain))
            message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.Body, Encoding.UTF8, MediaTypeNames.Text.Plain));
        AddHtml(message, "<!doctype html><html><body><div style=\"white-space:pre-wrap\">"
            + WebUtility.HtmlEncode(message.Body) + "</div></body></html>");
    }
}
