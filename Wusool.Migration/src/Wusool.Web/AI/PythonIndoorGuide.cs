using System.Net.Http.Json;
using System.Text.Json;
using Wusool.Application.Catalog;

namespace Wusool.Web.AI;

public sealed record GuideStep(string Instruction, string Landmark);
public sealed record GuideResult(string WhereYouAre, IReadOnlyList<GuideStep> Steps,
    IReadOnlyList<string> Accessibility, IReadOnlyList<string> Hazards, string Confidence, bool AskStaff);

public interface IWusoolGuide
{
    Task<GuideResult> Guide(byte[] photo, string context, string language, CancellationToken ct);
}

public sealed class PythonIndoorGuide(HttpClient http, IConfiguration config) : IWusoolGuide
{
    public async Task<GuideResult> Guide(byte[] photo, string context, string language, CancellationToken ct)
    {
        var ar = language == "ar";
        GuideResult Ask(string detailAr, string detailEn) => new(ar ? detailAr : detailEn,
            [new(ar ? "اسأل موظف الفرع عن الطريق." : "Ask a member of staff for directions.",
                 ar ? "موظف الفرع" : "Branch staff")], [], [], "low", true);

        if (!context.StartsWith("Navigation profile: orange-irbid\n", StringComparison.Ordinal))
            return Ask("ما عندي مسار داخلي موثّق لهذا الفرع.", "There is no documented indoor route available for this branch.");
        if (!config.GetValue<bool>("OrangeGuide:Enabled"))
            throw new ResourceFailure(503, "GUIDE_DISABLED", "Local Python guidance is disabled.");
        var endpoint = PythonVision.LocalEndpoint(config["OrangeGuide:Endpoint"], 8780);
        var lines = context.Split('\n');
        if (lines.Contains("Visitor booked staff assistance: yes", StringComparer.Ordinal))
            return Ask("الحجز يتضمن مساعدة من الموظفين.", "This booking includes staff assistance.");
        var service = lines.FirstOrDefault(line => line.StartsWith("Booked service (destination): ", StringComparison.Ordinal));
        const string destinationPrefix = "Booked service (destination): ";
        var destination = service is null ? "" : service[destinationPrefix.Length..].Trim();
        // A service title is not necessarily a physical room. Only match exact documented names.
        var match = destination.ToLowerInvariant() switch
        {
            "مكتب المدير" or "manager office" or "manager's office" or "مكتب المدير (manager office)" => "manager_office",
            "الاستقبال" or "reception" or "الاستقبال (reception)" => "reception",
            "قاعة التدريس" or "training room" or "قاعة التدريس (training room)" => "training_hall",
            _ => null
        };
        if (match is null)
            return Ask("مكان الخدمة داخل المبنى مش موثّق بالدليل.", "The booked service does not identify a documented destination.");

        // The booking contract does not carry the visitor's route mode. The live guide lets them choose it.
        try
        {
            using var frame = new ByteArrayContent(photo);
            frame.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
            using var result = await http.PostAsync(new Uri(endpoint, "/api/locate"), frame, ct);
            if (!result.IsSuccessStatusCode)
                throw new ResourceFailure(503, "GUIDE_UNAVAILABLE", "Local Python guidance could not read the photo.");
            using var document = JsonDocument.Parse(await result.Content.ReadAsStringAsync(ct));
            var root = document.RootElement;
            if (!root.TryGetProperty("confident", out var certain) || certain.ValueKind != JsonValueKind.True
                || !root.TryGetProperty("auto", out var found) || found.ValueKind != JsonValueKind.String)
                return Ask("المعلم في الصورة غير مؤكد.", "The landmark in the photo could not be confirmed.");
            var origin = found.GetString();
            if (origin == match)
                return new(ar ? "المعلم الظاهر يطابق الوجهة." : "The visible landmark matches the destination.",
                    [new(ar ? "تحقق من اسم المكان على اللافتة." : "Check the sign to confirm the destination.",
                        ar ? "لافتة الوجهة" : "Destination sign")], [], [], "medium", false);
            return new(ar ? "تعرّف دليل أورنج على معلم في الصورة." : "The Orange guide recognized a landmark in the photo.",
                [new(ar ? "افتح دليل أورنج واختر الوجهة ونوع المسار." : "Open the Orange guide and choose your destination and route type.",
                    ar ? "دليل أورنج إربد" : "Orange Irbid guide")], [], [], "medium", false);
        }
        catch (HttpRequestException)
        {
            throw new ResourceFailure(503, "GUIDE_UNAVAILABLE", "Start the local Python guide.");
        }
        catch (JsonException)
        {
            throw new ResourceFailure(502, "AI_INVALID_OUTPUT", "The guide returned an invalid response.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ResourceFailure(504, "AI_TIMEOUT", "Photo localization timed out.");
        }
    }
}
