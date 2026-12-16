using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Wusool.Application.Bookings;
using Wusool.Application.Catalog;
using Wusool.Application.Communication;
using Wusool.Application.Profiles;
using Wusool.Web.Authentication;

namespace Wusool.Web.AI.Assistant;

/// <summary>The signed-in (or anonymous) person the assistant acts for. Built by the server, never by the model.</summary>
public sealed record AssistantUser(string? Id, string Role, string Name, bool Arabic, double? Latitude, double? Longitude)
{
    public bool SignedIn => Id is not null;
    public BookingActor Actor => new(Id ?? throw new ResourceFailure(401, "UNAUTHENTICATED", "Sign in first."), Role);
}

/// <summary>How much a tool can change. Write and Destructive tools must always require the user's confirmation.</summary>
public enum AssistantRisk { Read, UiOnly, ReversibleWrite, Write, Destructive }

public sealed record ToolSpec(string Name, string Description, JsonObject Parameters, string[] Roles, bool Confirm = false)
{
    /// <summary>Risk class of the tool. Anything not listed in <see cref="AssistantToolRisk"/> is read-only.</summary>
    public AssistantRisk Risk => AssistantToolRisk.Of(Name);
}

public static class AssistantToolRisk
{
    private static readonly Dictionary<string, AssistantRisk> Classes = new(StringComparer.Ordinal)
    {
        ["set_theme"] = AssistantRisk.UiOnly, ["set_language"] = AssistantRisk.UiOnly, ["set_text_size"] = AssistantRisk.UiOnly,
        ["set_accessibility"] = AssistantRisk.UiOnly, ["fill_field"] = AssistantRisk.UiOnly, ["undo_last_change"] = AssistantRisk.UiOnly,
        ["save_favorite"] = AssistantRisk.ReversibleWrite,
        ["create_booking"] = AssistantRisk.Write, ["reschedule_booking"] = AssistantRisk.Write, ["create_support_request"] = AssistantRisk.Write,
        ["cancel_booking"] = AssistantRisk.Destructive,
    };

    public static AssistantRisk Of(string tool) => Classes.TryGetValue(tool, out var risk) ? risk : AssistantRisk.Read;
}

public sealed class ToolOutcome
{
    public JsonObject Result { get; init; } = new();
    public List<JsonObject> Cards { get; } = [];
    public List<JsonObject> Actions { get; } = [];
    public List<string> Memory { get; } = [];
}

/// <summary>
/// The only operations the assistant can perform. Each one runs through the existing application
/// services with the caller's own identity, so business rules and ownership checks stay where they are.
/// Operations that change data return a signed confirmation card and only run after the user confirms.
/// </summary>
public sealed class AssistantTools(IServiceProvider services, IDataProtectionProvider protection, TimeProvider clock)
{
    public const string Anyone = "*";
    private const string TimeZoneId = "Asia/Amman";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private IDataProtector Protector => protection.CreateProtector("Wusool.Assistant.PendingAction.v1");
    private IDataProtector ConversationProtector => protection.CreateProtector("Wusool.Assistant.Choice.v1");

    private sealed record ConversationChoice(string UserId, DateTimeOffset Expires, JsonObject Choice);

    public JsonObject? ReadChoice(AssistantUser user, string? token)
    {
        if (user.Role != "User" || user.Id is null || token is null || token.Length > 8192) return null;
        try
        {
            var state = JsonSerializer.Deserialize<ConversationChoice>(ConversationProtector.Unprotect(token));
            return state?.UserId == user.Id && state.Expires >= clock.GetUtcNow() ? state.Choice : null;
        }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or JsonException or FormatException)
        {
            return null;
        }
    }

    public string? SaveChoice(AssistantUser user, string tool, IEnumerable<JsonObject> cards, JsonObject? arguments = null, JsonObject? result = null)
    {
        if (user.Role != "User" || user.Id is null) return null;
        var shown = cards as IReadOnlyCollection<JsonObject> ?? cards.ToList();
        var choice = Draft(tool, shown, arguments, result) ?? Proposal(tool, shown, arguments);
        foreach (var card in choice is null ? shown : [])
        {
            if (card["type"]?.GetValue<string>() == "slots" && card["slots"] is JsonArray { Count: > 0 } slots)
            {
                choice = new JsonObject { ["type"] = "slots", ["items"] = new JsonArray(slots.Take(12).Select(x => x?.DeepClone()).ToArray()),
                    ["branch"] = card["branchId"]?.DeepClone(), ["service"] = card["serviceId"]?.DeepClone(), ["date"] = card["date"]?.DeepClone(),
                    ["assistant"] = card["assistant"]?.DeepClone(), ["booking"] = card["rescheduleOf"]?.DeepClone() };
            }
            else if (card["type"]?.GetValue<string>() == "bookings" && card["items"] is JsonArray { Count: > 0 } bookings)
            {
                choice = new JsonObject { ["type"] = "bookings", ["tool"] = tool is "cancel_booking" or "show_qr_pass" or "reschedule_booking" or "indoor_guidance" ? tool : "track_visit",
                    ["items"] = new JsonArray(bookings.Select(x => x?["id"]?.DeepClone()).ToArray()) };
                var followUp = new JsonObject();
                foreach (var key in new[] { "arriving", "date", "time", "reason" })
                    if (arguments?[key] is JsonValue value && value.ToJsonString().Length <= 500)
                        followUp[key] = value.DeepClone();
                choice["arguments"] = followUp;
            }
            else if (card["type"]?.GetValue<string>() == "places" && card["items"] is JsonArray { Count: 1 } places)
            {
                choice = new JsonObject { ["type"] = "place", ["items"] = new JsonArray(places[0]?["id"]?.DeepClone()) };
            }
            else if (card["type"]?.GetValue<string>() == "tracking")
            {
                choice = new JsonObject { ["type"] = "bookings", ["tool"] = "track_visit",
                    ["items"] = new JsonArray(card["booking"]?["id"]?.DeepClone()) };
            }
        }
        return choice is null ? null : ConversationProtector.Protect(JsonSerializer.Serialize(new ConversationChoice(user.Id, clock.GetUtcNow().AddMinutes(15), choice)));
    }
    /// <summary>A booking step that stopped for one missing detail: the user's next words fill that detail instead of starting over.</summary>
    private static JsonObject? Draft(string tool, IReadOnlyCollection<JsonObject> cards, JsonObject? arguments, JsonObject? result)
    {
        if (tool is not ("check_availability" or "create_booking") || result is null) return null;
        var missing = (string?)result["error"] == "assistance_required" ? "assistance"
            : result["needs_choice"] is not null && result["services"] is JsonArray ? "service" : null;
        if (missing is null) return null;
        var kept = new JsonObject();
        foreach (var key in new[] { "branch", "service", "date", "time", "period", "purpose", "needs_assistant" })
            if (arguments?[key] is JsonValue value && value.ToJsonString().Length <= 300)
                kept[key] = value.DeepClone();
        var draft = new JsonObject { ["type"] = "draft", ["tool"] = tool, ["missing"] = missing, ["arguments"] = kept };
        if (missing == "service")
        {
            kept.Remove("service");
            var items = cards.FirstOrDefault(c => (string?)c["type"] == "services")?["items"] as JsonArray;
            if (items is not { Count: > 0 }) return null;
            draft["services"] = new JsonArray(items.Take(8).Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x?["id"]?.ToString(),
                ["name"] = x?["name"]?.ToString() is { Length: > 60 } full ? full[..60] : x?["name"]?.ToString()
            }).ToArray());
        }
        return draft;
    }
    /// <summary>A change waiting on the confirmation card, so "no, make it Sunday" corrects it instead of starting over.
    /// It only remembers what was asked for: any corrected change goes through the tool and a new card again.</summary>
    private static JsonObject? Proposal(string tool, IReadOnlyCollection<JsonObject> cards, JsonObject? arguments)
    {
        if (tool is not ("create_booking" or "reschedule_booking" or "cancel_booking") || !cards.Any(c => (string?)c["type"] == "confirm"))
            return null;
        var kept = new JsonObject();
        foreach (var key in new[] { "branch", "service", "booking", "date", "time", "purpose", "needs_assistant", "reason" })
            if (arguments?[key] is JsonValue value && value.ToJsonString().Length <= 300)
                kept[key] = value.DeepClone();
        return new JsonObject { ["type"] = "proposal", ["tool"] = tool, ["arguments"] = kept };
    }
    private T Get<T>() where T : notnull => services.GetRequiredService<T>();

    // ------------------------------------------------------------------ catalog of tools
    private static JsonObject Schema(string json) => (JsonObject)JsonNode.Parse(json.Replace("@BRANCH", BranchArg).Replace("@BOOKING", BookingArg))!;
    private const string BranchArg = """{"type":"string","description":"Branch or organization name as the user said it, or its id from an earlier result"}""";
    private const string BookingArg = """{"type":"string","description":"Booking reference or id from an earlier result; omit to use the user's next upcoming booking"}""";

    private static readonly ToolSpec[] Catalog =
    [
        new("search_places", "Find published organizations and branches by name, service or city.",
            Schema("""{"type":"object","properties":{"query":{"type":"string","description":"Name, organization or service to search for"},"city":{"type":"string"},"facility":{"type":"string","enum":["accessibleEntrance","entranceRamp","accessibleParking","accessibleRestroom","elevator","hearingSupport","brailleSigns"],"description":"Only places with this verified accessibility facility"}}}"""), [Anyone]),
        new("nearby_places", "Find the nearest accessible branches to the user's current location.",
            Schema("""{"type":"object","properties":{"query":{"type":"string","description":"Optional name or service filter"}}}"""), [Anyone]),
        new("branch_details", "Show a branch: address, accessibility facilities, services and opening hours.",
            Schema("""{"type":"object","properties":{"branch":@BRANCH},"required":["branch"]}"""), [Anyone]),
        new("list_services", "List the services a branch offers (or search services by name across branches).",
            Schema("""{"type":"object","properties":{"branch":@BRANCH,"query":{"type":"string"}}}"""), [Anyone]),
        new("directions_to_branch", "Help the user get to a branch: open directions on the map.",
            Schema("""{"type":"object","properties":{"branch":@BRANCH},"required":["branch"]}"""), [Anyone]),
        new("list_jobs", "List open job vacancies (recruitment).", Schema("""{"type":"object","properties":{}}"""), [Anyone]),
        new("open_page", "Open a page of the Wusool website.",
            Schema("""{"type":"object","properties":{"page":{"type":"string","enum":["home","map","organizations","services","my_bookings","plan_visit","favorites","notifications","accessibility_preferences","account_settings","profile","help_support","support_request","recruitment","reviews","sign_in","register","org_dashboard","org_branches","org_bookings","org_subscription","admin_dashboard","admin_organizations","admin_tickets","admin_audit"]}},"required":["page"]}"""), [Anyone]),
        new("set_theme", "Switch the website between light mode, dark (night) mode and the system setting.",
            Schema("""{"type":"object","properties":{"mode":{"type":"string","enum":["light","dark","system"]}},"required":["mode"]}"""), [Anyone]),
        new("set_language", "Switch the website language.",
            Schema("""{"type":"object","properties":{"language":{"type":"string","enum":["ar","en"]}},"required":["language"]}"""), [Anyone]),
        new("set_text_size", "Make the website text bigger or smaller.",
            Schema("""{"type":"object","properties":{"size":{"type":"string","enum":["normal","large","xlarge"]}},"required":["size"]}"""), [Anyone]),
        new("set_accessibility", "Turn accessibility display options on or off: high contrast, reduced motion, strong focus outlines.",
            Schema("""{"type":"object","properties":{"contrast":{"type":"boolean"},"reduce_motion":{"type":"boolean"},"focus":{"type":"boolean"}}}"""), [Anyone]),
        new("read_page", "Read the current page aloud to the user.", Schema("""{"type":"object","properties":{}}"""), [Anyone]),
        new("highlight_element", "Point at a button, link, heading or field on the current page by its visible text, to guide the user to it. Only highlights; never clicks.",
            Schema("""{"type":"object","properties":{"text":{"type":"string","description":"Visible label of the element, as shown on the page"}},"required":["text"]}"""), [Anyone]),
        new("fill_field", "Type a value the user dictated into a field of the form on the current page, found by its label. Never submits the form and never touches password, code or payment fields.",
            Schema("""{"type":"object","properties":{"label":{"type":"string"},"value":{"type":"string"}},"required":["label","value"]}"""), [Anyone]),
        new("show_assistant_history", "Show the user's own recent assistant operations (what the assistant ran for them and whether it worked).",
            Schema("""{"type":"object","properties":{}}"""), ["User", "Organization", "Admin"]),
        new("undo_last_change", "Undo the last website setting (theme, language, text size, accessibility option) or form field the assistant changed on this page.",
            Schema("""{"type":"object","properties":{}}"""), [Anyone]),

        new("list_my_bookings", "List the user's own bookings (appointments/visits).",
            Schema("""{"type":"object","properties":{"which":{"type":"string","enum":["upcoming","all","today"]}}}"""), ["User"]),
        new("check_availability", "Get the free appointment times of a branch service on a date.",
            Schema("""{"type":"object","properties":{"branch":@BRANCH,"service":{"type":"string","description":"Service name or id; omit when the branch has one service"},"date":{"type":"string","description":"yyyy-MM-dd"},"needs_assistant":{"type":"boolean"},"period":{"type":"string","enum":["morning","afternoon"]}},"required":["branch","date","needs_assistant"]}"""), ["User"]),
        new("create_booking", "Prepare an appointment for confirmation. If the user explicitly asks for the soonest appointment across days, set earliest=true and omit date and time.",
            Schema("""{"type":"object","properties":{"branch":@BRANCH,"service":{"type":"string"},"date":{"type":"string","description":"yyyy-MM-dd"},"time":{"type":"string","description":"HH:mm"},"earliest":{"type":"boolean"},"needs_assistant":{"type":"boolean"},"purpose":{"type":"string"}},"required":["branch","needs_assistant"]}"""), ["User"], Confirm: true),
        new("cancel_booking", "Cancel one of the user's bookings. The user confirms on a card first.",
            Schema("""{"type":"object","properties":{"booking":@BOOKING,"reason":{"type":"string"}}}"""), ["User"], Confirm: true),
        new("reschedule_booking", "Show available times for a new date, or prepare a reschedule confirmation when the user chooses a time.",
            Schema("""{"type":"object","properties":{"booking":@BOOKING,"date":{"type":"string"},"time":{"type":"string"},"reason":{"type":"string"}},"required":["date"]}"""), ["User"], Confirm: true),
        new("show_qr_pass", "Show the QR visit pass of a booking.",
            Schema("""{"type":"object","properties":{"booking":@BOOKING}}"""), ["User"]),
        new("track_visit", "Show the live status of a visit (journey, queue number).",
            Schema("""{"type":"object","properties":{"booking":@BOOKING,"arriving":{"type":"boolean","description":"True only if the user says they reached the branch and want to check in."}}}"""), ["User"]),
        new("indoor_guidance", "Guide a user to the existing indoor guidance page for an owned, eligible QR-verified visit. Never creates directions or verifies location.",
            Schema("""{"type":"object","properties":{"booking":@BOOKING}}"""), ["User"]),
        new("list_favorites", "List the user's saved (favorite) branches and services.", Schema("""{"type":"object","properties":{}}"""), ["User"]),
        new("save_favorite", "Add a branch to favorites or remove it.",
            Schema("""{"type":"object","properties":{"branch":@BRANCH,"saved":{"type":"boolean"}},"required":["branch"]}"""), ["User"]),
        new("list_notifications", "List the user's latest notifications.", Schema("""{"type":"object","properties":{}}"""), ["User"]),
        new("list_support_requests", "List the user's help and support requests and their status.", Schema("""{"type":"object","properties":{}}"""), ["User"]),
        new("create_support_request", "Open a help/support request. The user confirms on a card first.",
            Schema("""{"type":"object","properties":{"subject":{"type":"string"},"description":{"type":"string"}},"required":["subject","description"]}"""), ["User"], Confirm: true),
        new("list_my_applications", "List the user's job applications.", Schema("""{"type":"object","properties":{}}"""), ["User"]),

        new("organization_overview", "Show the staff member's organization membership: branches and permissions.", Schema("""{"type":"object","properties":{}}"""), ["Organization"]),
        new("list_visitor_bookings", "List visitor bookings the staff member or admin is allowed to see.", Schema("""{"type":"object","properties":{"day":{"type":"string","enum":["today"],"description":"Set only when the user asks about today"}}}"""), ["Organization", "Admin"]),
        new("organization_dashboard", "Show the staff member's organization dashboard figures (bookings, visits, applications) for the branches they manage.", Schema("""{"type":"object","properties":{}}"""), ["Organization"]),
        new("organization_subscription", "Show the organization's subscription plan and its status.", Schema("""{"type":"object","properties":{}}"""), ["Organization"]),
        new("organization_support", "List the organization's own help and support requests and their status.", Schema("""{"type":"object","properties":{}}"""), ["Organization"]),
        new("admin_recent_audit", "Admin only: show the latest entries of the platform audit log.", Schema("""{"type":"object","properties":{}}"""), ["Admin"]),
        new("admin_assistant_activity", "Admin only: show the latest operations the assistant ran for any account, with who and whether it worked.", Schema("""{"type":"object","properties":{}}"""), ["Admin"]),
    ];

    public IReadOnlyList<ToolSpec> For(AssistantUser user) =>
        Catalog.Where(t => t.Roles.Contains(Anyone) || user.SignedIn && t.Roles.Contains(user.Role)).ToArray();

    public static IReadOnlyList<ToolSpec> All => Catalog;

    public static JsonArray Describe(IEnumerable<ToolSpec> tools, AssistantUser? user = null) =>
        new(tools.Select(t => (JsonNode)new JsonObject
        {
            ["name"] = t.Name,
            ["description"] = t.Description + (t.Confirm ? " (needs the user's confirmation)" : ""),
            ["parameters"] = t.Name == "open_page" && user is not null ? PageSchema(user) : t.Parameters.DeepClone()
        }).ToArray());

    // ------------------------------------------------------------------ dispatch
    public async Task<ToolOutcome> RunAsync(AssistantUser user, string name, JsonObject args, CancellationToken ct)
    {
        var spec = For(user).FirstOrDefault(t => t.Name == name);
        if (spec is null)
            return Fail(user.SignedIn ? "This action is not available for your account." : "Sign in to use this.",
                user.SignedIn ? "not_permitted" : "sign_in_required", signIn: !user.SignedIn);
        try
        {
            if (user.Role == "Admin" && name is "list_visitor_bookings" or "admin_recent_audit" or "admin_assistant_activity")
                await RequireAdminRead(user, ct);
            return name switch
            {
                "search_places" => await SearchPlaces(user, Text(args, "query"), Text(args, "city"), Text(args, "facility"), ct),
                "nearby_places" => await NearbyPlaces(user, Text(args, "query"), ct),
                "branch_details" => await BranchDetails(user, Text(args, "branch"), ct),
                "list_services" => await ListServices(user, Text(args, "branch"), Text(args, "query"), ct),
                "directions_to_branch" => await Directions(user, Text(args, "branch"), ct),
                "list_jobs" => await Jobs(user, ct),
                "open_page" => await OpenPage(user, Text(args, "page"), ct),
                "set_theme" => ClientSetting(user, "theme", "mode", Text(args, "mode"), ["light", "dark", "system"]),
                "set_language" => ClientSetting(user, "language", "value", Text(args, "language"), ["ar", "en"]),
                "set_text_size" => await TextSize(user, Text(args, "size"), ct),
                "set_accessibility" => await Accessibility(user, Bool(args, "contrast"), Bool(args, "reduce_motion"), Bool(args, "focus"), ct),
                "highlight_element" => ClientText(user, "highlight", "text", Text(args, "text"), 80),
                "fill_field" => FillField(Text(args, "label"), Text(args, "value")),
                "show_assistant_history" => await History(user, ct),
                "undo_last_change" => Action(new JsonObject { ["type"] = "undo" }, "Undoing the last change the assistant made, if there is one."),
                "read_page" => Action(new JsonObject { ["type"] = "readPage" }, "Reading the page aloud."),
                "list_my_bookings" => await MyBookings(user, Text(args, "which"), ct),
                "check_availability" => await Availability(user, Text(args, "branch"), Text(args, "service"), Text(args, "date"), Bool(args, "needs_assistant"), Text(args, "period"), ct),
                "create_booking" => await ProposeBooking(user, args, ct),
                "cancel_booking" => await ProposeCancel(user, Text(args, "booking"), Text(args, "reason"), ct),
                "reschedule_booking" => await ProposeReschedule(user, Text(args, "booking"), Text(args, "date"), Text(args, "time"), Text(args, "reason"), ct),
                "show_qr_pass" => await QrPass(user, Text(args, "booking"), ct),
                "track_visit" => await Track(user, Text(args, "booking"), Bool(args, "arriving") == true, ct),
                "indoor_guidance" => await IndoorGuidance(user, Text(args, "booking"), ct),
                "list_favorites" => await Favorites(user, ct),
                "save_favorite" => await SaveFavorite(user, Text(args, "branch"), Bool(args, "saved") ?? true, ct),
                "list_notifications" => await Notifications(user, ct),
                "list_support_requests" => await SupportList(user, ct),
                "create_support_request" => ProposeSupport(user, Text(args, "subject"), Text(args, "description")),
                "list_my_applications" => await Applications(user, ct),
                "organization_overview" => await OrganizationOverview(user, ct),
                "list_visitor_bookings" => await VisitorBookings(user, Text(args, "day") == "today", ct),
                "organization_dashboard" => await Portal(user, "dashboard", ct),
                "organization_subscription" => await Portal(user, "subscription", ct),
                "organization_support" => await Portal(user, "support", ct),
                "admin_recent_audit" => await AdminAudit(ct),
                "admin_assistant_activity" => await AdminActivity(ct),
                _ => Fail("Unknown action.", "unknown")
            };
        }
        catch (ResourceFailure e)
        {
            return Fail(e.Message, e.Code.ToLowerInvariant(), signIn: e.Status == 401);
        }
    }

    // ------------------------------------------------------------------ places
    private async Task<ToolOutcome> SearchPlaces(AssistantUser user, string? query, string? city, string? facility, CancellationToken ct)
    {
        // A facility search looks at every published place, not only the first page of them.
        var places = facility is not null && string.IsNullOrWhiteSpace(query) ? await AllPlaces(ct) : await Find(query, ct);
        if (!string.IsNullOrWhiteSpace(city))
        {
            var c = Normalize(city);
            // The branch name counts too: "Orange — Aqaba" is in Aqaba even when its city field was entered wrongly.
            var inCity = places.Where(p => Normalize((p.City ?? "") + " " + (p.Address ?? "") + " " + p.BranchName).Contains(c, StringComparison.Ordinal)).ToList();
            places = inCity;
        }
        if (facility is not null)
            places = places.Where(p => p.Facilities.Any(f => f.Available == true && string.Equals(f.Code, facility, StringComparison.OrdinalIgnoreCase))).ToList();
        var outcome = PlacesOutcome(user, places.Take(6).ToList(), missing: places.Count == 0);
        if (facility is not null && places.Count == 0)
            outcome.Result["reply"] = user.Arabic
                ? "ما في فرع منشور موثّق فيه هالتجهيز لحد هلأ. بتقدر تتأكد من الفرع مباشرة قبل الزيارة."
                : "No published branch has this facility verified yet. Please check with the branch before visiting.";
        return outcome;
    }

    private async Task<ToolOutcome> NearbyPlaces(AssistantUser user, string? query, CancellationToken ct)
    {
        if (user.Latitude is not double lat || user.Longitude is not double lng)
        {
            var o = new ToolOutcome { Result = new JsonObject { ["ok"] = false, ["needs_location"] = true,
                ["message"] = "The user's location is not shared. A card asks them to share it." } };
            o.Cards.Add(new JsonObject { ["type"] = "location" });
            return o;
        }
        var all = string.IsNullOrWhiteSpace(query) ? await AllPlaces(ct) : await Find(query, ct);
        var near = all.Where(p => p.Latitude is not null && p.Longitude is not null)
            .Select(p => (Place: p, Km: Distance(lat, lng, (double)p.Latitude!, (double)p.Longitude!)))
            .OrderBy(x => x.Km).Take(5).ToList();
        return PlacesOutcome(user, near.Select(x => x.Place).ToList(), km: near.ToDictionary(x => x.Place.Id, x => x.Km));
    }

    private ToolOutcome PlacesOutcome(AssistantUser user, List<VisitorPlace> places, bool missing = false, Dictionary<Guid, double>? km = null)
    {
        var outcome = new ToolOutcome();
        var items = new JsonArray();
        var forModel = new JsonArray();
        foreach (var p in places)
        {
            items.Add(new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.BranchName, ["organization"] = p.OrganizationName, ["city"] = p.City, ["address"] = p.Address,
                ["category"] = p.Category, ["score"] = p.Score, ["latitude"] = p.Latitude, ["longitude"] = p.Longitude,
                ["distanceKm"] = km is not null && km.TryGetValue(p.Id, out var d) ? Math.Round(d, 1) : null,
                ["facilities"] = new JsonArray(p.Facilities.Where(f => f.Available == true).Select(f => (JsonNode)f.Code).ToArray()),
                ["services"] = new JsonArray(p.Services.Take(6).Select(s => (JsonNode)new JsonObject { ["id"] = s.Id, ["name"] = s.Name }).ToArray()),
                ["planUrl"] = user.Role == "User" ? $"/user/html/plan-visit.html?placeId={p.Id}" : null,
                ["detailsUrl"] = user.Role == "User" ? $"/user/html/user-place-details.html?id={p.Id}" : $"/visitor/html/place-details.html?id={p.Id}"
            });
            forModel.Add(new JsonObject
            {
                ["id"] = p.Id.ToString(), ["branch"] = p.BranchName, ["organization"] = p.OrganizationName, ["city"] = p.City,
                ["distance_km"] = km is not null && km.TryGetValue(p.Id, out var dd) ? Math.Round(dd, 1) : null,
                ["services"] = new JsonArray(p.Services.Take(6).Select(s => (JsonNode)s.Name).ToArray())
            });
            outcome.Memory.Add($"branch \"{p.OrganizationName} - {p.BranchName}\" id={p.Id} services: {string.Join(", ", p.Services.Take(4).Select(s => $"\"{s.Name}\" id={s.Id}"))}");
        }
        if (places.Count > 0) outcome.Cards.Add(new JsonObject { ["type"] = "places", ["items"] = items });
        var result = new JsonObject { ["ok"] = true, ["count"] = places.Count, ["places"] = forModel };
        if (missing)
        {
            result["ok"] = false;
            result["reply"] = user.Arabic ? "ما لقيت فرع منشور لهالبحث. جرّب اسم الفرع أو المنطقة." : "I found no published branch for that search. Try a branch or area name.";
        }
        return With(outcome, result);
    }

    private async Task<ToolOutcome> BranchDetails(AssistantUser user, string? branch, CancellationToken ct)
    {
        var (place, outcome) = await Branch(branch, ct);
        if (place is null) return outcome!;
        object? hours = null;
        try { hours = await Get<IPublicDiscovery>().HoursAsync(place.Id, ct); } catch (ResourceFailure) { }
        var o = PlacesOutcome(user, [place]);
        if (hours is not null)
        {
            var h = JsonSerializer.SerializeToNode(hours, Web);
            o.Cards.Add(new JsonObject { ["type"] = "hours", ["place"] = place.BranchName, ["hours"] = h });
            o.Result["hours"] = Trim(h, 1200);
        }
        o.Result["description"] = place.Description is { Length: > 0 } text ? text[..Math.Min(400, text.Length)] : null;
        o.Result["verified_facilities"] = new JsonArray(place.Facilities.Where(f => f.Available == true).Select(f => (JsonNode)f.Code).ToArray());
        return o;
    }

    private async Task<ToolOutcome> ListServices(AssistantUser user, string? branch, string? query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(branch))
        {
            var places = await Find(query, ct);
            var o = new ToolOutcome();
            var items = places.SelectMany(p => p.Services.Select(s => (p, s)))
                .Where(x => string.IsNullOrWhiteSpace(query) || Matches(x.s.Name + " " + x.s.Category + " " + x.p.BranchName + " " + x.p.OrganizationName, query))
                .Take(12).ToList();
            o.Cards.Add(new JsonObject { ["type"] = "services", ["items"] = new JsonArray(items.Select(x => (JsonNode)ServiceCard(user, x.p, x.s)).ToArray()) });
            foreach (var x in items.Take(6)) o.Memory.Add($"service \"{x.s.Name}\" id={x.s.Id} at branch \"{x.p.BranchName}\" id={x.p.Id}");
            return With(o, new JsonObject { ["ok"] = true, ["count"] = items.Count,
                ["services"] = new JsonArray(items.Select(x => (JsonNode)$"{x.s.Name} - {x.p.OrganizationName} {x.p.BranchName}").ToArray()) });
        }
        if (branch.Contains(','))
        {
            // The few branches that were just shown together: only their services, never the whole directory.
            var group = new List<VisitorPlace>();
            foreach (var id in branch.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(6))
            {
                if (!Guid.TryParse(id, out _)) continue;
                var (one, _) = await Branch(id, ct);
                if (one is not null) group.Add(one);
            }
            if (group.Count == 0) return Fail("Which branch? Ask the user.", "missing_branch");
            var many = new ToolOutcome();
            var all = group.SelectMany(p => p.Services.Select(s => (p, s))).Take(12).ToList();
            many.Cards.Add(new JsonObject { ["type"] = "services", ["items"] = new JsonArray(all.Select(x => (JsonNode)ServiceCard(user, x.p, x.s)).ToArray()) });
            foreach (var p in group) many.Memory.Add($"branch \"{p.BranchName}\" id={p.Id} services: {string.Join(", ", p.Services.Take(6).Select(s => $"\"{s.Name}\" id={s.Id}"))}");
            return With(many, new JsonObject { ["ok"] = true, ["count"] = all.Count,
                ["services"] = new JsonArray(all.Select(x => (JsonNode)$"{x.s.Name} - {x.p.OrganizationName} {x.p.BranchName}").ToArray()) });
        }
        var (place, failure) = await Branch(branch, ct);
        if (place is null) return failure!;
        var outcome = new ToolOutcome();
        outcome.Cards.Add(new JsonObject { ["type"] = "services", ["items"] = new JsonArray(place.Services.Select(s => (JsonNode)ServiceCard(user, place, s)).ToArray()) });
        outcome.Memory.Add($"branch \"{place.BranchName}\" id={place.Id} services: {string.Join(", ", place.Services.Take(6).Select(s => $"\"{s.Name}\" id={s.Id}"))}");
        return With(outcome, new JsonObject { ["ok"] = true, ["branch"] = place.BranchName, ["count"] = place.Services.Count,
            ["services"] = new JsonArray(place.Services.Select(s => (JsonNode)new JsonObject { ["id"] = s.Id.ToString(), ["name"] = s.Name, ["category"] = s.Category }).ToArray()) });
    }

    private static JsonObject ServiceCard(AssistantUser user, VisitorPlace p, PublicService s) => new()
    {
        ["id"] = s.Id, ["name"] = s.Name, ["description"] = s.Description, ["category"] = s.Category,
        ["branchId"] = p.Id, ["branch"] = p.BranchName, ["organization"] = p.OrganizationName,
        ["planUrl"] = user.Role == "User" ? $"/user/html/plan-visit.html?placeId={p.Id}" : null
    };

    private async Task<ToolOutcome> Directions(AssistantUser user, string? branch, CancellationToken ct)
    {
        var (place, failure) = await Branch(branch, ct);
        if (place is null) return failure!;
        if (place.Latitude is null || place.Longitude is null)
            return Fail("This branch has no published map location.", "no_location");
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "navigation", ["name"] = place.BranchName, ["organization"] = place.OrganizationName,
            ["address"] = place.Address, ["city"] = place.City, ["latitude"] = place.Latitude, ["longitude"] = place.Longitude,
            ["distanceKm"] = user.Latitude is double la && user.Longitude is double lo ? Math.Round(Distance(la, lo, (double)place.Latitude, (double)place.Longitude), 1) : null });
        return With(o, new JsonObject { ["ok"] = true, ["branch"] = place.BranchName, ["address"] = place.Address, ["note"] = "A card with an Open directions button is shown. Nothing was opened yet; tell the user to press the button." });
    }

    private async Task<ToolOutcome> Jobs(AssistantUser user, CancellationToken ct)
    {
        var data = JsonSerializer.SerializeToNode(await Get<IPublicDiscovery>().JobsAsync(1, ct), Web);
        var items = Items(data).Take(8).ToList();
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "jobs", ["items"] = new JsonArray(items.Select(i => i.DeepClone()).ToArray()),
            ["url"] = user.Role == "User" ? "/user/html/recruitment.html" : "/visitor/html/login.html" });
        var reply = items.Count == 0 ? (user.Arabic ? "ما في شواغر منشورة حالياً." : "There are no published vacancies right now.")
            : user.Role == "User" ? (user.Arabic ? "هاي الشواغر المنشورة. شوف الشروط قبل ما تقدّم." : "These are the published vacancies. Check the requirements before applying.")
            : (user.Arabic ? "هاي الشواغر المنشورة. سجّل دخول بحساب مستخدم إذا بدك تقدّم." : "These are the published vacancies. Sign in as a user to apply.");
        return With(o, new JsonObject { ["ok"] = true, ["reply"] = reply, ["count"] = items.Count, ["jobs"] = Trim(new JsonArray(items.Select(i => i.DeepClone()).ToArray()), 1500) });
    }

    // ------------------------------------------------------------------ client settings & pages
    private static readonly Dictionary<string, (string Url, string Role)> Pages = new()
    {
        ["home"] = ("/user/html/user-dashboard.html", "User"), ["map"] = ("/user/html/explore-places.html", "User"),
        ["organizations"] = ("/user/html/institutions.html", "User"), ["services"] = ("/user/html/service-directory.html", "User"),
        ["my_bookings"] = ("/user/html/my-visits.html", "User"), ["plan_visit"] = ("/user/html/plan-visit.html", "User"),
        ["favorites"] = ("/user/html/saved-places.html", "User"), ["notifications"] = ("/user/html/notifications.html", "User"),
        ["accessibility_preferences"] = ("/user/html/accessibility-preferences.html", "User"), ["account_settings"] = ("/user/html/account-settings.html", "User"),
        ["profile"] = ("/user/html/user-profile.html", "User"), ["help_support"] = ("/user/html/help-support.html", "User"),
        ["support_request"] = ("/user/html/support-request.html", "User"), ["recruitment"] = ("/user/html/recruitment.html", "User"),
        ["reviews"] = ("/user/html/community-reviews.html", "User"),
        ["my_reviews"] = ("/user/html/my-reviews.html", "User"), ["write_review"] = ("/user/html/my-visits.html", "User"),
        ["my_tickets"] = ("/user/html/my-tickets.html", "User"),
        ["org_add_branch"] = ("/org/html/add-branch.html", "Organization"), ["org_branch_edit"] = ("/org/html/branches.html", "Organization"),
        ["org_branch_hours"] = ("/org/html/branches.html", "Organization"), ["org_branch_access"] = ("/org/html/branches.html", "Organization"),
        ["org_branch_photos"] = ("/org/html/branches.html", "Organization"), ["org_branch_review"] = ("/org/html/branches.html", "Organization"),
        ["org_visit_reviews"] = ("/org/html/visit-reviews.html", "Organization"), ["org_subscription_manage"] = ("/org/html/subscription-management.html", "Organization"),
        ["org_settings"] = ("/org/html/organization-settings.html", "Organization"), ["org_support"] = ("/org/html/help-support.html", "Organization"),
        ["org_audit"] = ("/org/html/audit-log.html", "Organization"), ["org_reset"] = ("/org/html/reset-data.html", "Organization"),
        ["admin_account_data"] = ("/admin/html/account-data-review.html", "Admin"), ["admin_impersonation"] = ("/admin/html/admin-impersonation.html", "Admin"),
        ["admin_recommendations"] = ("/admin/html/admin-smart-recommendations.html", "Admin"), ["admin_copilot"] = ("/admin/html/admin-ai-copilot.html", "Admin"),
        ["org_dashboard"] = ("/org/html/organization-dashboard.html", "Organization"), ["org_branches"] = ("/org/html/branches.html", "Organization"),
        ["org_bookings"] = ("/org/html/visitor-tickets.html", "Organization"), ["org_subscription"] = ("/org/html/subscription-plans.html", "Organization"),
        ["org_notifications"] = ("/org/html/notifications.html", "Organization"), ["org_recruitment"] = ("/org/html/recruitment.html", "Organization"),
        ["admin_dashboard"] = ("/admin/html/admin-dashboard.html", "Admin"), ["admin_organizations"] = ("/admin/html/admin-organizations.html", "Admin"),
        ["admin_tickets"] = ("/admin/html/admin-tickets.html", "Admin"), ["admin_audit"] = ("/admin/html/admin-audit-log.html", "Admin"),
        ["admin_branches"] = ("/admin/html/admin-branches.html", "Admin"), ["admin_users"] = ("/admin/html/admin-users.html", "Admin"),
        ["admin_roles"] = ("/admin/html/admin-roles.html", "Admin"), ["admin_sessions"] = ("/admin/html/admin-device-sessions.html", "Admin"),
        ["admin_security"] = ("/admin/html/admin-security-center.html", "Admin"), ["admin_search"] = ("/admin/html/admin-global-search.html", "Admin"),
        ["admin_reports"] = ("/admin/html/admin-reports.html", "Admin"), ["admin_exports"] = ("/admin/html/admin-export-center.html", "Admin"),
        ["admin_reviews"] = ("/admin/html/admin-reviews.html", "Admin"), ["admin_media"] = ("/admin/html/admin-media-library.html", "Admin"),
        ["admin_subscriptions"] = ("/admin/html/admin-subscriptions.html", "Admin"), ["admin_jobs"] = ("/admin/html/recruitment.html", "Admin"),
        ["admin_announcements"] = ("/admin/html/admin-announcements.html", "Admin"), ["admin_maintenance"] = ("/admin/html/admin-maintenance.html", "Admin"),
        ["admin_settings"] = ("/admin/html/admin-settings.html", "Admin"), ["admin_health"] = ("/admin/html/admin-system-health.html", "Admin"),
        ["admin_errors"] = ("/admin/html/admin-error-center.html", "Admin"), ["admin_recovery"] = ("/admin/html/admin-recovery-center.html", "Admin"),
    };

    private static readonly Dictionary<string, string> PublicPages = new()
    {
        ["home"] = "/visitor/html/home.html", ["map"] = "/visitor/html/accessibility-map.html", ["organizations"] = "/visitor/html/accessibility-map.html",
        ["services"] = "/visitor/html/accessibility-map.html", ["reviews"] = "/visitor/html/community-reviews.html",
        ["sign_in"] = "/visitor/html/login.html", ["register"] = "/visitor/html/register.html", ["help_support"] = "/visitor/html/contact.html",
        ["org_sign_in"] = "/org/html/organization-login.html", ["org_register"] = "/org/html/organization-register.html",
        ["admin_sign_in"] = "/admin/html/admin-login.html", ["forgot_password"] = "/account/forgot-password",
        ["booking_information"] = "/visitor/html/booking-information.html", ["job_opportunities"] = "/visitor/html/job-opportunities.html",
        ["smart_match"] = "/visitor/html/smart-match.html",
    };

    /// <summary>What to say when a page is opened for a request the user has to finish there.</summary>
    private static readonly Dictionary<string, (string Ar, string En)> PageReplies = new()
    {
        ["account_settings"] = ("افتح إعدادات الحساب واختار تغيير كلمة المرور. عبّي حقول كلمة المرور داخل الصفحة.", "Open account settings and choose Change password. Type the passwords on the page."),
        ["profile"] = ("افتح ملفك الشخصي وعدّل بياناتك. من نفس الصفحة بتختار ملف السيرة الذاتية وترفعه.", "Open your profile to edit your details. You can choose and upload your CV there."),
        ["my_reviews"] = ("هاي تقييماتك. اختار التقييم عشان تشوف التعديل المتاح.", "These are your reviews. Choose one to see what you can change."),
        ["write_review"] = ("افتح الزيارة المكتملة وقيّمها من هناك. راجع تعليقك قبل الإرسال.", "Open the completed visit to rate it, and check your comment before sending."),
        ["accessibility_preferences"] = ("افتح احتياجات الوصول وراجعها.", "Open your accessibility preferences and review them."),
        ["booking_information"] = ("اختار الفرع والخدمة. سجّل دخول بحساب مستخدم عشان تفحص المواعيد وتحجز.", "Choose a branch and service, then sign in as a user to check times and book."),
        ["smart_match"] = ("خلّينا نبحث عن خيارات حسب المعلومات المنشورة.", "Let's look for options using the published information."),
        ["sign_in"] = ("سجّل دخول بحساب المستخدم عشان تكمل.", "Sign in with a user account to continue."),
        ["register"] = ("هاي صفحة التسجيل للمستخدم. دخّل بياناتك فيها.", "This is the user sign-up page. Enter your details there."),
        ["forgot_password"] = ("ابدأ من استعادة كلمة المرور واتبع التعليمات اللي بتظهر بالصفحة.", "Start password recovery and follow the steps on the page."),
        ["org_sign_in"] = ("هاي صفحة الدخول للمؤسسات.", "This is the organization sign-in page."),
        ["org_register"] = ("هاي صفحة التسجيل للمؤسسات.", "This is the organization sign-up page."),
        ["admin_sign_in"] = ("إذا عندك حساب إدارة، افتح صفحة دخول الإدارة وكمّل التحقق هناك.", "If you have an admin account, open admin sign-in and complete verification there."),
        ["org_add_branch"] = ("افتح إضافة فرع. جهّز اسم الفرع وعنوانه وراجع السعة المتاحة للاشتراك.", "Open Add branch. Have the name and address ready and check your plan capacity."),
        ["org_branch_edit"] = ("افتح الفرع من القائمة وعدّله. راجع البيانات قبل الحفظ.", "Open the branch from the list and edit it. Check the details before saving."),
        ["org_branch_hours"] = ("افتح ساعات الفرع وعدّلها. إذا ظهر تأثير على حجوزات قائمة، راجعها قبل الاعتماد.", "Open the branch hours. If existing bookings are affected, review them before applying."),
        ["org_branch_access"] = ("افتح ميزات الوصول للفرع وسجّل المعلومة مع الدليل المتاح.", "Open the branch accessibility features and record the detail with its evidence."),
        ["org_branch_photos"] = ("افتح صور الفرع واختار الصورة اللي بدك ترفعها أو تعدّلها.", "Open the branch photos and choose the picture to upload or change."),
        ["org_branch_review"] = ("افتح الفرع من القائمة وشوف حالة المراجعة والمتطلبات.", "Open the branch to see its review status and requirements."),
        ["org_visit_reviews"] = ("هاي تقييمات الزيارات المتاحة لفروعك.", "These are the visit reviews for your branches."),
        ["org_recruitment"] = ("افتح الطلب بالتوظيف وشوف الإجراء المتاح لمرحلته.", "Open the application in Recruitment to see the action available at its stage."),
        ["org_subscription_manage"] = ("افتح إدارة الاشتراك وراجع السعة والمبلغ قبل أي دفع.", "Open subscription management and check capacity and amount before paying."),
        ["org_settings"] = ("افتح إعدادات المؤسسة وراجع التغيير قبل الحفظ.", "Open organization settings and check the change before saving."),
        ["org_audit"] = ("افتح سجل المؤسسة وشوف التغييرات ضمن صلاحيتك.", "Open the organization log to see changes within your permissions."),
        ["org_reset"] = ("راجع نطاق العملية والإجراءات المتاحة بحسابك.", "Review what this would affect and what your account may do."),
        ["admin_dashboard"] = ("افتح لوحة الإدارة وشوف السجلات المنتظرة، من الأقدم.", "Open the admin dashboard and start with the oldest pending records."),
        ["admin_search"] = ("افتح البحث الشامل واختار السجل اللي بتقصده.", "Open global search and choose the record you mean."),
        ["admin_organizations"] = ("افتح ملف المؤسسة وشوف إجراءات المراجعة المتاحة لحسابك.", "Open the organization record to see the review actions you have."),
        ["admin_account_data"] = ("افتح مراجعة بيانات الحساب وشوف الإجراءات المتاحة.", "Open account data review to see the available actions."),
        ["admin_branches"] = ("راجع المتطلبات والسبب قبل اعتماد قرار المراجعة.", "Check the requirements and reason before deciding the review."),
        ["admin_tickets"] = ("افتح سجل الزيارة وشوف الإجراءات المصرّح فيها.", "Open the visit record to see the permitted actions."),
        ["admin_users"] = ("افتح سجل الحساب وشوف الإجراءات المتاحة.", "Open the account record to see the available actions."),
        ["admin_roles"] = ("راجع الحساب والصلاحية المطلوبة والسبب في إدارة الأدوار.", "Check the account, permission and reason in role management."),
        ["admin_sessions"] = ("راجع الجلسة وأكّد الإنهاء من صفحة الجلسات.", "Review the session and confirm ending it on the sessions page."),
        ["admin_security"] = ("افتح تفاصيل الحدث ضمن صلاحيتك.", "Open the event details within your permissions."),
        ["admin_impersonation"] = ("راجع نطاق وصلاحية جلسة المراجعة داخل صفحة الإدارة.", "Check the scope and permission of the review session on that page."),
        ["admin_reports"] = ("افتح التقارير واختار الفترة والجهة.", "Open reports and choose the period and organization."),
        ["admin_exports"] = ("حدّد نوع التقرير والفترة ونطاق السجلات قبل طلب التصدير.", "Choose report type, period and scope before requesting the export."),
        ["admin_reviews"] = ("افتح التقييم وشوف خيارات الإشراف المصرّح فيها.", "Open the review to see the permitted moderation options."),
        ["admin_media"] = ("افتح المرفق من مكتبة الوسائط ضمن نطاقك.", "Open the attachment in the media library."),
        ["admin_recommendations"] = ("افتح إعدادات التوصيات وشوف القواعد والبيانات المتاحة.", "Open recommendation settings to see the rules and data."),
        ["admin_subscriptions"] = ("افتح تفاصيل الاشتراك وسجل الفواتير.", "Open the subscription details and invoice history."),
        ["admin_jobs"] = ("افتح السجل وراجع القرار المسموح.", "Open the record and review the permitted decision."),
        ["admin_announcements"] = ("راجع نص الإعلان والجمهور وموعد النشر قبل اعتماده.", "Check the text, audience and publish time before approving."),
        ["admin_maintenance"] = ("افتح الصيانة وحدّد النطاق وبداية ونهاية النافذة.", "Open maintenance and set the scope, start and end."),
        ["admin_settings"] = ("افتح الإعداد وراجع القيمة الجديدة قبل الحفظ.", "Open the setting and check the new value before saving."),
        ["admin_health"] = ("افتح صحة النظام وشوف آخر فحص لكل خدمة.", "Open system health to see the latest check of each service."),
        ["admin_errors"] = ("افتح السياق المسجّل للحادثة قبل اتخاذ الإجراء.", "Open the recorded context before acting on the incident."),
        ["admin_recovery"] = ("افتح السجل وراجع أهلية الاسترجاع والتأثير المعروض.", "Open the record and check recovery eligibility and impact."),
    };

    private static bool CanOpenPublic(AssistantUser user, string page) =>
        !user.SignedIn || page is "map" or "reviews" or "job_opportunities";

    private static JsonObject PageSchema(AssistantUser user)
    {
        var schema = Schema("""{"type":"object","properties":{"page":{"type":"string"}},"required":["page"]}""");
        schema["properties"]!["page"]!["enum"] = new JsonArray(Pages.Where(p => user.SignedIn && p.Value.Role == user.Role).Select(p => p.Key)
            .Union(PublicPages.Keys.Where(p => CanOpenPublic(user, p))).Select(p => (JsonNode?)p).ToArray());
        return schema;
    }

    private static string? AdminPagePermission(string page) => page switch
    {
        "admin_users" or "admin_security" or "admin_sessions" => "security.accounts.read",
        "admin_roles" => "security.permissions.manage",
        _ => null
    };

    private async Task<ToolOutcome> OpenPage(AssistantUser user, string? page, CancellationToken ct)
    {
        page ??= "";
        string? url = null;
        if (Pages.TryGetValue(page, out var p) && user.SignedIn && p.Role == user.Role) url = p.Url;
        else if (PublicPages.TryGetValue(page, out var pub) && CanOpenPublic(user, page)) url = pub;
        else if (page is "sign_in" or "register" && user.SignedIn) return Fail("The user is already signed in.", "already_signed_in");
        if (url is null)
            return Fail(user.SignedIn ? "That page is not part of this account." : "That page needs the user to sign in first.",
                user.SignedIn ? "not_permitted" : "sign_in_required", signIn: !user.SignedIn);
        if (user.Role == "Admin" && url.StartsWith("/admin/html/", StringComparison.Ordinal))
        {
            await RequireAdminRead(user, ct);
            if (AdminPagePermission(page) is { } permission && !await Get<AdminSecurity>().Granted(user.Id!, permission, ct))
                return Fail("This page requires an additional administrative permission.", "not_permitted");
        }
        if (page == "org_bookings" && user.Role == "Organization")
        {
            // The same service as the reception page enforces live membership, scope and entitlement.
            await Get<IBookings>().ListAsync(user.Actor, 1, 1, ct);
        }
        else if (user.Role == "Organization")
        {
            var membership = await Get<IOrganizationAccess>().ContextAsync(user.Id!, ct);
            if (membership is null || membership.OrganizationStatus != "active" || membership.ApprovalStatus != "approved")
                return Fail("An active, approved organization membership is required.", "not_permitted");
        }
        var title = user.Arabic ? "افتح الصفحة" : "Open the page";
        if (page == "org_bookings")
            title = user.Arabic ? "افتح الاستقبال وتحقّق من رمز QR قبل استلام الزائر." : "Open reception and verify the QR code before receiving the visitor.";
        var outcome = new ToolOutcome();
        outcome.Cards.Add(Result(true, title, null, url));
        var reply = PageReplies.TryGetValue(page, out var text) ? (user.Arabic ? text.Ar : text.En) : title;
        return With(outcome, new JsonObject { ["ok"] = true, ["reply"] = reply });
    }

    private async Task RequireAdminRead(AssistantUser user, CancellationToken ct)
    {
        if (!await Get<AdminSecurity>().Granted(user.Id!, "admin.read", ct))
            throw new ResourceFailure(403, "NOT_PERMITTED", "Administrative read permission is required.");
    }

    private static ToolOutcome ClientSetting(AssistantUser user, string type, string key, string? value, string[] allowed)
    {
        if (value is null || !allowed.Contains(value)) return Fail("Unsupported value.", "invalid");
        return Action(new JsonObject { ["type"] = type, [key] = value }, "Done in the browser.");
    }

    private async Task<ToolOutcome> TextSize(AssistantUser user, string? size, CancellationToken ct)
    {
        if (size is not ("normal" or "large" or "xlarge")) return Fail("Unsupported text size.", "invalid");
        return await SavePreferences(user, s => s with { Size = size }, new JsonObject { ["type"] = "textSize", ["size"] = size }, ct);
    }

    private async Task<ToolOutcome> Accessibility(AssistantUser user, bool? contrast, bool? motion, bool? focus, CancellationToken ct) =>
        await SavePreferences(user, s => s with { Contrast = contrast ?? s.Contrast, Motion = motion ?? s.Motion, Focus = focus ?? s.Focus },
            new JsonObject { ["type"] = "a11y", ["contrast"] = contrast, ["motion"] = motion, ["focus"] = focus }, ct);

    private async Task<ToolOutcome> SavePreferences(AssistantUser user, Func<AccessibilitySettings, AccessibilitySettings> change, JsonObject action, CancellationToken ct)
    {
        var o = new ToolOutcome();
        o.Actions.Add(action);
        if (user.Role != "User")
            return With(o, new JsonObject { ["ok"] = true, ["applied"] = "this browser" });
        var store = Get<IAccessibilityPreferences>();
        var current = await store.GetAsync(user.Id!, ct);
        var saved = await store.SaveAsync(user.Id!, change(current.Settings), !current.Exists, current.Version, ct);
        o.Actions[0]["settings"] = JsonSerializer.SerializeToNode(saved.Settings, Web);
        return With(o, new JsonObject { ["ok"] = true, ["applied"] = "saved to the user's accessibility preferences" });
    }

    // ------------------------------------------------------------------ bookings
    private async Task<IReadOnlyList<BookingData>> Bookings(AssistantUser user, CancellationToken ct) =>
        (await Get<IBookings>().ListAsync(user.Actor, 1, 50, ct)).Items;

    private string Today => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), TimeZoneId).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static bool Active(BookingData b) => b.Status is "pending" or "confirmed" && !b.StartPassed;

    private async Task<ToolOutcome> MyBookings(AssistantUser user, string? which, CancellationToken ct)
    {
        var all = await Bookings(user, ct);
        var filtered = which == "today" ? all.Where(b => b.Date == Today) : which == "all" ? all : all.Where(Active);
        var list = filtered.OrderBy(b => b.Date).ThenBy(b => b.Time).Take(8).ToList();
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "bookings", ["items"] = new JsonArray(list.Select(b => (JsonNode)BookingCard(b)).ToArray()) });
        foreach (var b in list) o.Memory.Add($"booking {b.Reference} id={b.Id} {b.Date} {b.Time} {b.Status} at \"{b.BranchName}\" service \"{b.ServiceName}\"");
        return With(o, new JsonObject { ["ok"] = true, ["count"] = list.Count, ["total"] = all.Count, ["scope"] = which ?? "upcoming",
            ["bookings"] = new JsonArray(list.Select(b => (JsonNode)BookingSummary(b)).ToArray()) });
    }

    private static JsonObject BookingCard(BookingData b) => new()
    {
        ["id"] = b.Id, ["reference"] = b.Reference, ["place"] = b.BranchName, ["placeEn"] = b.BranchNameEn, ["service"] = b.ServiceName,
        ["serviceEn"] = b.ServiceNameEn, ["date"] = b.Date, ["time"] = b.Time, ["status"] = b.Status, ["journey"] = b.JourneyState,
        ["assistant"] = b.RequiresAssistant, ["address"] = b.Address, ["url"] = $"/user/html/visit-details.html?id={b.Id}"
    };

    private static JsonObject BookingSummary(BookingData b) => new()
    {
        ["reference"] = b.Reference, ["branch"] = b.BranchName, ["service"] = b.ServiceName, ["date"] = b.Date, ["time"] = b.Time, ["status"] = b.Status
    };

    private async Task<(BookingData? Booking, ToolOutcome? Failure)> Booking(AssistantUser user, string? text, CancellationToken ct, bool pickNext = true, bool activeOnly = true)
    {
        if (Guid.TryParse(text, out var id))
            return (await Get<IBookings>().GetAsync(user.Actor, id, ct), null);
        var all = await Bookings(user, ct);
        var pool = activeOnly ? all.Where(Active).ToList() : all.ToList();
        BookingData? hit = null;
        if (!string.IsNullOrWhiteSpace(text))
        {
            var t = text.Trim();
            hit = all.FirstOrDefault(b => b.Reference.Equals(t, StringComparison.OrdinalIgnoreCase));
            if (hit is null)
            {
                var references = t.Length >= 4 ? all.Where(b => b.Reference.Contains(t, StringComparison.OrdinalIgnoreCase)).ToList() : new List<BookingData>();
                if (references.Count == 1) hit = references[0];
                else if (references.Count > 1) pool = references;
                else
                {
                    var named = pool.Where(b => Matches(b.BranchName + " " + b.BranchNameEn + " " + b.ServiceName + " " + b.ServiceNameEn, t)).ToList();
                    if (named.Count == 1) hit = named[0];
                    else if (named.Count > 1) pool = named;
                    else return (null, Fail("No matching booking is available to this account.", "not_found"));
                }
            }
        }
        else if (pool.Count == 1) hit = pool[0];
        else if (pool.Count > 1 && pickNext)
            hit = pool.Where(Active).OrderBy(b => b.Date).ThenBy(b => b.Time).FirstOrDefault()
                ?? pool.OrderByDescending(b => b.Date).ThenByDescending(b => b.Time).First();
        if (hit is not null) return (hit, null);
        var o = new ToolOutcome();
        if (pool.Count > 0) o.Cards.Add(new JsonObject { ["type"] = "bookings", ["items"] = new JsonArray(pool.Take(6).Select(b => (JsonNode)BookingCard(b)).ToArray()) });
        foreach (var b in pool.Take(6)) o.Memory.Add($"booking {b.Reference} id={b.Id} {b.Date} {b.Time} at \"{b.BranchName}\"");
        return (null, With(o, new JsonObject { ["ok"] = false, ["needs_choice"] = pool.Count > 0,
            ["message"] = pool.Count > 0 ? "Ask the user which booking they mean." : "The user has no matching active booking.",
            ["reply"] = pool.Count > 0 ? null : user.Arabic ? "ما عندك زيارة قادمة. بدك تبلّش بخدمة معيّنة؟" : "You have no upcoming visit. Would you like to start with a service?",
            ["bookings"] = new JsonArray(pool.Take(6).Select(b => (JsonNode)BookingSummary(b)).ToArray()) }));
    }

    private async Task<(VisitorPlace Place, PublicService Service)?> Slot(string? branch, string? service, ToolOutcome holder, CancellationToken ct)
    {
        var (place, failure) = await Branch(branch, ct);
        if (place is null) { Copy(failure!, holder); return null; }
        PublicService? s = null;
        if (!string.IsNullOrWhiteSpace(service))
        {
            if (Guid.TryParse(service, out var sid)) s = place.Services.FirstOrDefault(x => x.Id == sid);
            else
            {
                var exact = place.Services.Where(x => Normalize(x.Name) == Normalize(service)).ToList();
                var matches = exact.Count > 0 ? exact : place.Services.Where(x => Matches(x.Name + " " + x.Category, service)).ToList();
                if (matches.Count == 1) s = matches[0];
            }
        }
        else if (place.Services.Count == 1) s = place.Services[0];
        if (s is not null) return (place, s);
        holder.Cards.Add(new JsonObject { ["type"] = "services", ["items"] = new JsonArray(place.Services.Select(x => (JsonNode)ServiceCard(new(null, "User", "", false, null, null), place, x)).ToArray()) });
        holder.Memory.Add($"branch \"{place.BranchName}\" id={place.Id} services: {string.Join(", ", place.Services.Take(6).Select(x => $"\"{x.Name}\" id={x.Id}"))}");
        With(holder, new JsonObject { ["ok"] = false, ["needs_choice"] = true, ["message"] = place.Services.Count == 0
                ? "This branch has no bookable published services." : "Ask the user which service they want.",
            ["branch"] = place.BranchName, ["services"] = new JsonArray(place.Services.Select(x => (JsonNode)x.Name).ToArray()) });
        return null;
    }

    private bool PassedAppointment(string date, string? time = null)
    {
        var now = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(), TimeZoneId);
        var day = DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var today = DateOnly.FromDateTime(now.DateTime);
        return day < today || (day == today && time is not null && TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture) <= TimeOnly.FromDateTime(now.DateTime));
    }
    private static ToolOutcome PastAppointment() => Fail("The date or time has already passed in Jordan. Choose a future appointment.", "appointment_passed");

    private async Task<ToolOutcome> Availability(AssistantUser user, string? branch, string? service, string? date, bool? requestedAssistant, string? period, CancellationToken ct)
    {
        var o = new ToolOutcome();
        if (requestedAssistant is null) return Fail("Ask whether the visit needs staff assistance or not.", "assistance_required");
        var assistant = requestedAssistant.Value;
        if (!ValidDate(date)) return Fail("Give the date as yyyy-MM-dd.", "invalid_date");
        if (PassedAppointment(date!)) return PastAppointment();
        var slot = await Slot(branch, service, o, ct);
        if (slot is null) return o;
        var (place, s) = slot.Value;
        var data = JsonSerializer.SerializeToNode(await Get<IBookings>().AvailabilityAsync(user.Id!, place.Id, s.Id, date!, assistant, ct), Web)!;
        var times = new JsonArray((data["slots"] as JsonArray ?? []).Where(t => period switch
        {
            "morning" => string.CompareOrdinal(t?.ToString(), "12:00") < 0,
            "afternoon" => string.CompareOrdinal(t?.ToString(), "12:00") >= 0,
            _ => true
        }).Select(t => t?.DeepClone()).ToArray());
        o.Cards.Add(new JsonObject { ["type"] = "slots", ["branchId"] = place.Id, ["serviceId"] = s.Id, ["place"] = place.BranchName,
            ["service"] = s.Name, ["date"] = date, ["assistant"] = assistant, ["slots"] = times.DeepClone(), ["reason"] = data["reason"]?.DeepClone() });
        o.Memory.Add($"availability {date} at \"{place.BranchName}\" id={place.Id} service \"{s.Name}\" id={s.Id}: {string.Join(" ", times.Take(12).Select(t => t?.ToString()))}");
        return With(o, new JsonObject { ["ok"] = true, ["branch"] = place.BranchName, ["service"] = s.Name, ["date"] = date,
            ["free_times"] = new JsonArray(times.Take(24).Select(t => t?.DeepClone()).ToArray()), ["reason"] = data["reason"]?.DeepClone() });
    }

    private async Task<ToolOutcome> ProposeBooking(AssistantUser user, JsonObject args, CancellationToken ct)
    {
        var date = Text(args, "date"); var time = Text(args, "time");
        var earliest = Bool(args, "earliest") == true && date is null && time is null;
        if (!earliest && (!ValidDate(date) || !ValidTime(time))) return Fail("Give the date as yyyy-MM-dd and the time as HH:mm.", "invalid_time");
        if (!earliest && PassedAppointment(date!, time)) return PastAppointment();
        var o = new ToolOutcome();
        var slot = await Slot(Text(args, "branch"), Text(args, "service"), o, ct);
        if (slot is null) return o;
        var (place, s) = slot.Value;
        var requestedAssistant = Bool(args, "needs_assistant");
        if (requestedAssistant is null) return Fail("Ask whether the visit needs staff assistance or not.", "assistance_required");
        var assistant = requestedAssistant.Value;
        var bookings = Get<IBookings>();
        if (earliest)
        {
            const int searchDays = 30;
            var start = DateOnly.ParseExact(Today, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            for (var offset = 0; offset < searchDays; offset++)
            {
                date = start.AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var available = JsonSerializer.SerializeToNode(await bookings.AvailabilityAsync(user.Id!, place.Id, s.Id, date, assistant, ct), Web)!;
                time = (available["slots"] as JsonArray)?.Select(t => t?.GetValue<string>())
                    .FirstOrDefault(t => ValidTime(t) && !PassedAppointment(date, t));
                if (time is not null) break;
                if (available["reason"]?.GetValue<string>() is "BRANCH_BOOKING_DISABLED" or "SERVICE_UNAVAILABLE" or "ENTITLEMENT_REQUIRED" or "HOURS_UNAVAILABLE")
                    return With(o, new JsonObject { ["ok"] = false, ["reply"] = user.Arabic
                        ? "الحجز الإلكتروني مش متاح لهالخدمة بهالفرع حاليًا." : "Online booking is unavailable for this service at this branch." });
            }
            if (time is null)
                return With(o, new JsonObject { ["ok"] = false, ["reply"] = user.Arabic
                    ? $"ما لقيت مواعيد متاحة خلال {searchDays} يوم. بدك تفحص خدمة أو فرع ثاني؟"
                    : $"I found no available appointments in the next {searchDays} days. Try another service or branch?" });
        }
        // Check against real availability before offering the confirmation.
        var data = earliest ? null : JsonSerializer.SerializeToNode(await bookings.AvailabilityAsync(user.Id!, place.Id, s.Id, date!, assistant, ct), Web);
        var times = (data?["slots"] as JsonArray ?? []).Select(t => t?.ToString()).ToList();
        if (!earliest && !times.Contains(time))
        {
            o.Cards.Add(new JsonObject { ["type"] = "slots", ["branchId"] = place.Id, ["serviceId"] = s.Id, ["place"] = place.BranchName,
                ["service"] = s.Name, ["date"] = date, ["assistant"] = assistant, ["slots"] = new JsonArray(times.Select(t => (JsonNode?)t).ToArray()) });
            return With(o, new JsonObject { ["ok"] = false, ["message"] = $"{time} is not free on {date}. Offer only free times shown; if empty explain the reason and ask for another day.",
                ["reason"] = data?["reason"]?.DeepClone(), ["free_times"] = new JsonArray(times.Take(16).Select(t => (JsonNode?)t).ToArray()) });
        }
        if (PassedAppointment(date!, time)) return PastAppointment();
        var purpose = (Text(args, "purpose") ?? s.Name).Trim();
        var pending = new JsonObject { ["branch"] = place.Id, ["service"] = s.Id, ["date"] = date, ["time"] = time,
            ["assistant"] = assistant, ["purpose"] = purpose.Length > 400 ? purpose[..400] : purpose, ["key"] = Guid.NewGuid() };
        var proposed = Confirmation(user, "create_booking", pending, user.Arabic ? "تأكيد الحجز" : "Confirm booking", danger: false,
            [(user.Arabic ? "الفرع" : "Branch", $"{place.OrganizationName} — {place.BranchName}"), (user.Arabic ? "الخدمة" : "Service", s.Name),
             (user.Arabic ? "الموعد" : "When", $"{DateOnly.ParseExact(date!, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("dddd", CultureInfo.GetCultureInfo(user.Arabic ? "ar-JO" : "en-US"))} · {date} · {time} · Asia/Amman"), (user.Arabic ? "مرافق" : "Assistance", assistant ? (user.Arabic ? "نعم" : "Yes") : (user.Arabic ? "لا" : "No"))]);
        if (earliest)
        {
            var weekday = DateOnly.ParseExact(date!, "yyyy-MM-dd", CultureInfo.InvariantCulture)
                .ToString("dddd", CultureInfo.GetCultureInfo(user.Arabic ? "ar-JO" : "en-US"));
            proposed.Result["reply"] = user.Arabic
                ? $"أقرب موعد لـ{s.Name} في {place.BranchName} يوم {weekday} {date} الساعة {time}. أحجزلك؟ أكّد من البطاقة."
                : $"The earliest appointment at {place.BranchName} is {weekday}, {date} at {time}. Shall I book it? Confirm on the card.";
            proposed.Cards[0]["earliest"] = true;
        }
        // The assistant remembers the request that produced this card, from ids the server itself just checked, so "go back",
        // "change only the time" and "the same service next week" point at it and never at a guess.
        proposed.Memory.Add($"previous booking branch={place.Id} service={s.Id} date={date} time={time} assist={(assistant ? "yes" : "no")}");
        proposed.Memory.Add("pending booking none");
        return proposed;
    }

    private async Task<ToolOutcome> ProposeCancel(AssistantUser user, string? text, string? reason, CancellationToken ct)
    {
        var (b, failure) = await Booking(user, text, ct, pickNext: false);
        if (b is null) return failure!;
        if (b.Status is not ("pending" or "confirmed" or "waitlisted"))
            return await Track(user, b.Id.ToString(), false, ct);
        var pending = new JsonObject { ["booking"] = b.Id, ["version"] = b.Version, ["revision"] = b.Revision,
            ["reason"] = string.IsNullOrWhiteSpace(reason) ? "Cancelled with the Wusool assistant" : reason[..Math.Min(400, reason.Length)] };
        return Confirmation(user, "cancel_booking", pending, user.Arabic ? "إلغاء الحجز" : "Cancel booking", danger: true,
            [(user.Arabic ? "الحجز" : "Booking", b.Reference), (user.Arabic ? "الفرع" : "Branch", b.BranchName), (user.Arabic ? "الموعد" : "When", $"{b.Date} · {b.Time}")]);
    }

    private async Task<ToolOutcome> ProposeReschedule(AssistantUser user, string? text, string? date, string? time, string? reason, CancellationToken ct)
    {
        if (!ValidDate(date) || (time is not null && !ValidTime(time))) return Fail("Give the new date as yyyy-MM-dd and the time as HH:mm.", "invalid_time");
        if (PassedAppointment(date!, time)) return PastAppointment();
        var (b, failure) = await Booking(user, text, ct, pickNext: false);
        if (b is null) return failure!;
        if (b.AppointmentProposal is not null)
            return await Track(user, b.Id.ToString(), false, ct);
        if (b.Status != "pending" && !(b.Status == "confirmed" && !b.RequiresAssistant && b.JourneyState == "not-started"))
            return await Track(user, b.Id.ToString(), false, ct);
        var data = JsonSerializer.SerializeToNode(await Get<IBookings>().AvailabilityAsync(user.Id!, b.BranchId, b.ServiceId, date!, b.RequiresAssistant, ct, b.Id), Web)!;
        var times = (data["slots"] as JsonArray ?? []).Select(t => t?.ToString()).ToList();
        if (!times.Contains(time))
        {
            var o = new ToolOutcome();
            o.Cards.Add(new JsonObject { ["type"] = "slots", ["branchId"] = b.BranchId, ["serviceId"] = b.ServiceId, ["place"] = b.BranchName,
                ["service"] = b.ServiceName, ["date"] = date, ["rescheduleOf"] = b.Reference, ["slots"] = new JsonArray(times.Select(t => (JsonNode?)t).ToArray()) });
            return With(o, new JsonObject { ["ok"] = time is null, ["date"] = date,
                ["reason"] = data["reason"]?.DeepClone(), ["free_times"] = new JsonArray(times.Take(16).Select(t => (JsonNode?)t).ToArray()) });
        }
        if (PassedAppointment(date!, time)) return PastAppointment();
        var pending = new JsonObject { ["booking"] = b.Id, ["version"] = b.Version, ["revision"] = b.Revision, ["branch"] = b.BranchId,
            ["service"] = b.ServiceId, ["date"] = date, ["time"] = time, ["assistant"] = b.RequiresAssistant,
            ["reason"] = string.IsNullOrWhiteSpace(reason) ? "Rescheduled with the Wusool assistant" : reason[..Math.Min(400, reason.Length)] };
        return Confirmation(user, "reschedule_booking", pending, user.Arabic ? "تغيير الموعد" : "Reschedule booking", danger: false,
            [(user.Arabic ? "الحجز" : "Booking", b.Reference), (user.Arabic ? "الفرع" : "Branch", b.BranchName),
             (user.Arabic ? "من" : "From", $"{b.Date} · {b.Time}"), (user.Arabic ? "إلى" : "To", $"{DateOnly.ParseExact(date!, "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("dddd", CultureInfo.GetCultureInfo(user.Arabic ? "ar-JO" : "en-US"))} · {date} · {time} · Asia/Amman")]);
    }

    private async Task<ToolOutcome> QrPass(AssistantUser user, string? text, CancellationToken ct)
    {
        var (b, failure) = await Booking(user, text, ct, pickNext: false);
        if (b is null) return failure!;
        var pass = await Get<IBookings>().PassAsync(user.Actor, b.Id, ct);
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "qr", ["payload"] = pass.Payload, ["reference"] = pass.Reference, ["date"] = pass.Date,
            ["time"] = pass.Time, ["place"] = b.BranchName, ["service"] = b.ServiceName });
        return With(o, new JsonObject { ["ok"] = true, ["reference"] = pass.Reference, ["date"] = pass.Date, ["time"] = pass.Time, ["shown"] = "QR code card" });
    }

    private async Task<ToolOutcome> Track(AssistantUser user, string? text, bool arriving, CancellationToken ct)
    {
        var (b, failure) = await Booking(user, text, ct, pickNext: !arriving, activeOnly: false);
        if (b is null) return failure!;
        var data = JsonSerializer.SerializeToNode(await Get<IBookings>().TrackingAsync(user.Actor, b.Id, ct), Web)!;
        var ar = user.Arabic;
        var when = $"{b.Date} · {b.Time}";
        if (arriving && data["canArrive"]?.GetValue<bool>() == true)
        {
            var pending = new JsonObject { ["booking"] = b.Id, ["version"] = b.Version, ["revision"] = b.Revision };
            return Confirmation(user, "arrive", pending, ar ? "أكّد تسجيل الوصول" : "Confirm arrival", danger: false,
                [(ar ? "الفرع" : "Branch", b.BranchName), (ar ? "الموعد" : "Appointment", when)]);
        }
        var reply = b.AppointmentProposal is { } proposal
            ? (ar ? $"الفرع اقترح {proposal.Date} الساعة {proposal.Time}. افتح المتابعة للرد." : $"The branch proposed {proposal.Date} at {proposal.Time}. Open tracking to respond.")
            : (b.Status, b.JourneyState) switch
            {
                ("pending", _) => ar ? $"موعد {b.BranchName} بانتظار موافقة الفرع." : $"Your appointment at {b.BranchName} is awaiting branch approval.",
                ("waitlisted", _) => ar ? "طلبك على قائمة الانتظار." : "Your request is on the waiting list.",
                ("cancelled", _) => ar ? "هالزيارة ملغاة. إذا لسا بدك الخدمة، اختار موعد جديد." : "This visit was cancelled. If you still need the service, choose a new time.",
                ("no-show", _) => ar ? "حالة الزيارة عدم حضور. إذا لسا بدك الخدمة، اختار موعد جديد." : "This visit was marked as a no-show. If you still need the service, choose a new time.",
                ("completed", _) => ar ? $"زيارتك لـ{b.BranchName} اكتملت." : $"Your visit to {b.BranchName} is complete.",
                ("in-progress", _) => ar ? "الفرع بلّش بخدمتك." : "The branch is serving you.",
                (_, "arrived") => (ar ? "وصولك مسجّل. تابع حالة الزيارة لحد ما يستلمك الاستقبال." : "Your arrival is recorded. Follow the visit until reception checks you in.")
                    + (data["queue"]?["number"] is { } number ? (ar ? $" رقم دورك {number}." : $" Your queue number is {number}.")
                        : (ar ? " رقم الدور لسا مش ظاهر لهالزيارة." : " No queue number is shown for this visit yet.")),
                (_, "on-the-way") when data["canArrive"]?.GetValue<bool>() == true => ar ? "افتح المتابعة لتسجيل الوصول عند الفرع." : "Open tracking to check in when you reach the branch.",
                ("confirmed", "not-started") when arriving => ar ? "حالة الرحلة لسا ما بلّشت. افتح التتبّع وشوف إجراء الزيارة المتاح." : "Your trip has not been started. Open tracking to see what you can do.",
                (_, "not-started") when data["canDepart"]?.GetValue<bool>() == true => ar ? "افتح المتابعة وسجّل انطلاقك لما تتحرّك." : "Open tracking and mark your departure when you leave.",
                ("confirmed", "not-started") when !b.StartPassed && !b.ScheduleBlocked && TimeOnly.TryParseExact(b.Time, "HH:mm", out var at) && at.Hour >= 2
                    => ar ? $"موعد {b.BranchName} يوم {b.Date} الساعة {b.Time}. تسجيل الانطلاق بيفتح الساعة {at.AddHours(-2):HH\\:mm} يوم الموعد."
                          : $"Your appointment at {b.BranchName} is {when}. Departure check-in opens at {at.AddHours(-2):HH\\:mm} that day.",
                _ => ar ? $"موعد {b.BranchName} هو {when}. افتح المتابعة لآخر حالة." : $"Your appointment at {b.BranchName} is {when}. Open tracking for the latest status."
            };
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "tracking", ["booking"] = BookingCard(b), ["queue"] = data["queue"]?.DeepClone(),
            ["canDepart"] = data["canDepart"]?.DeepClone(), ["canArrive"] = data["canArrive"]?.DeepClone(), ["url"] = $"/user/html/visit-details.html?id={b.Id}" });
        return With(o, new JsonObject { ["ok"] = true, ["reply"] = reply, ["booking"] = BookingSummary(b), ["journey"] = b.JourneyState, ["queue"] = data["queue"]?.DeepClone() });
    }

    // V3 delegates actual eligibility and navigation evidence to the existing navigation service.
    private async Task<ToolOutcome> IndoorGuidance(AssistantUser user, string? booking, CancellationToken ct)
    {
        var (b, failure) = await Booking(user, booking, ct, pickNext: false, activeOnly: false);
        if (b is null) return failure!;
        var eligible = await Get<Wusool.Web.AI.NavigationBookingGate>().Eligible(b.Id, b.BranchId, user.Id!, ct);
        var reply = eligible
            ? (user.Arabic ? "افتح تفاصيل الزيارة، وتحقق من وجود مسار داخلي معتمد وحدد موقعك الفعلي. ما بقدر أضمن الطريق من صورة." : "Open visit details to check for a reviewed route and confirm your actual landmark. A photo cannot guarantee safe passage.")
            : (user.Arabic ? "التوجيه الداخلي يحتاج زيارة مستلمة بعد التحقق من رمزها. افتح تفاصيل الزيارة وتابع حالتها." : "Indoor guidance requires a received, QR-verified visit. Open visit details and check its state.");
        var o = new ToolOutcome();
        o.Cards.Add(Result(eligible, user.Arabic ? "تفاصيل الزيارة والتوجيه" : "Visit and guidance", null, $"/user/html/visit-details.html?id={b.Id}"));
        return With(o, new JsonObject { ["ok"] = eligible, ["reply"] = reply });
    }

    // ------------------------------------------------------------------ personal resources
    private async Task<ToolOutcome> Favorites(AssistantUser user, CancellationToken ct)
    {
        var favorites = await Get<IUserPortal>().FavoritesAsync(user.Id!, ct);
        var branchIds = favorites.Where(f => f.Kind == "branch").Select(f => f.Id).Concat(favorites.Where(f => f.BranchId is not null).Select(f => f.BranchId!.Value)).Distinct().ToHashSet();
        var places = (await AllPlaces(ct)).Where(p => branchIds.Contains(p.Id)).ToList();
        var o = PlacesOutcome(user, places.Take(8).ToList());
        o.Result["favorites_total"] = favorites.Count;
        return o;
    }

    private async Task<ToolOutcome> SaveFavorite(AssistantUser user, string? branch, bool saved, CancellationToken ct)
    {
        var (place, failure) = await Branch(branch, ct);
        if (place is null) return failure!;
        await Get<IUserPortal>().SetFavoriteAsync(user.Id!, "branch", place.Id, saved, ct);
        var o = new ToolOutcome();
        o.Cards.Add(Result(true, saved ? (user.Arabic ? "انضاف للمفضلة" : "Added to favorites") : (user.Arabic ? "انشال من المفضلة" : "Removed from favorites"), place.BranchName));
        return With(o, new JsonObject { ["ok"] = true, ["branch"] = place.BranchName, ["saved"] = saved });
    }

    private async Task<ToolOutcome> Notifications(AssistantUser user, CancellationToken ct)
    {
        var page = await Get<IUserResources>().NotificationsAsync(user.Id!, 1, 8, ct);
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "notifications", ["url"] = "/user/html/notifications.html",
            ["items"] = new JsonArray(page.Items.Select(n => (JsonNode)new JsonObject { ["title"] = n.Title, ["message"] = n.Message, ["status"] = n.Status, ["at"] = n.CreatedAt }).ToArray()) });
        return With(o, new JsonObject { ["ok"] = true, ["total"] = page.Total, ["unread"] = page.Items.Count(n => n.Status != "read"),
            ["latest"] = new JsonArray(page.Items.Take(5).Select(n => (JsonNode)n.Title).ToArray()) });
    }

    private async Task<ToolOutcome> SupportList(AssistantUser user, CancellationToken ct)
    {
        var page = await Get<ISupportRequests>().ListAsync(user.Id!, 1, 8, ct);
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "support", ["url"] = "/user/html/help-support.html",
            ["items"] = new JsonArray(page.Items.Select(s => (JsonNode)new JsonObject { ["subject"] = s.Subject, ["status"] = s.Status, ["at"] = s.CreatedAt }).ToArray()) });
        var latest = page.Items.OrderByDescending(s => s.CreatedAt).FirstOrDefault();
        var reply = latest is null ? (user.Arabic ? "ما عندك طلبات دعم." : "You have no support requests.")
            : (user.Arabic ? $"آخر طلب دعم “{latest.Subject}” حالته {StatusText(latest.Status, true)}." : $"Your latest support request “{latest.Subject}” is {StatusText(latest.Status, false)}.");
        return With(o, new JsonObject { ["ok"] = true, ["reply"] = reply, ["total"] = page.Total,
            ["requests"] = new JsonArray(page.Items.Take(6).Select(s => (JsonNode)new JsonObject { ["subject"] = s.Subject, ["status"] = s.Status }).ToArray()) });
    }

    private ToolOutcome ProposeSupport(AssistantUser user, string? subject, string? description)
    {
        subject = subject?.Trim(); description = description?.Trim();
        if (string.IsNullOrEmpty(subject) || string.IsNullOrEmpty(description)) return Fail("Ask the user for a subject and a description.", "missing_details");
        var pending = new JsonObject { ["subject"] = subject[..Math.Min(150, subject.Length)], ["description"] = description[..Math.Min(3000, description.Length)], ["key"] = Guid.NewGuid() };
        return Confirmation(user, "create_support_request", pending, user.Arabic ? "إرسال طلب دعم" : "Send support request", danger: false,
            [(user.Arabic ? "الموضوع" : "Subject", subject), (user.Arabic ? "التفاصيل" : "Details", description.Length > 160 ? description[..160] + "…" : description)]);
    }

    /// <summary>Stored status codes in words a person can hear.</summary>
    private static string StatusText(string status, bool arabic) => !arabic ? status.Replace('-', ' ').Replace('_', ' ').ToLowerInvariant()
        : status.Replace('_', '-').ToLowerInvariant() switch
        {
            "open" or "new" => "مفتوح", "in-progress" => "قيد المعالجة", "pending" => "قيد الانتظار",
            "waiting" or "waiting-for-user" => "بانتظار ردّك", "resolved" => "تم الحل", "closed" => "مغلق",
            _ => status
        };

    private async Task<ToolOutcome> Applications(AssistantUser user, CancellationToken ct)
    {
        var data = JsonSerializer.SerializeToNode(await Get<IUserPortal>().ApplicationsAsync(user.Id!, ct, 1, 20), Web);
        var items = Items(data).Take(8).ToList();
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "applications", ["url"] = "/user/html/recruitment.html", ["items"] = new JsonArray(items.Select(i => i.DeepClone()).ToArray()) });
        var reply = items.Count == 0 ? (user.Arabic ? "ما عندك طلبات توظيف." : "You have no job applications.")
            : (user.Arabic ? "هاي طلباتك وحالتها. افتح الطلب لتشوف الإجراء المتاح." : "These are your applications. Open one to see what you can do next.");
        return With(o, new JsonObject { ["ok"] = true, ["reply"] = reply, ["count"] = items.Count, ["applications"] = Trim(new JsonArray(items.Select(i => i.DeepClone()).ToArray()), 1200) });
    }

    // ------------------------------------------------------------------ organization & admin
    private async Task<ToolOutcome> OrganizationOverview(AssistantUser user, CancellationToken ct)
    {
        var context = await Get<IOrganizationAccess>().ContextAsync(user.Id!, ct);
        if (context is null) return Fail("No active organization membership was found for this account.", "no_membership");
        var catalog = await Get<IUserPortal>().CatalogAsync(ct);
        var branches = catalog.Branches.Where(b => b.OrganizationId == context.OrganizationId && (context.AllBranches || context.BranchIds.Contains(b.Id))).ToList();
        var organization = catalog.Organizations.FirstOrDefault(x => x.Id == context.OrganizationId)?.Name;
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "organization", ["organization"] = organization, ["role"] = context.MembershipRole,
            ["status"] = context.OrganizationStatus, ["branches"] = new JsonArray(branches.Select(b => (JsonNode)b.BranchName).ToArray()),
            ["permissions"] = JsonSerializer.SerializeToNode(context.Permissions, Web), ["url"] = "/org/html/branches.html" });
        var approved = context.OrganizationStatus == "active" && context.ApprovalStatus == "approved";
        var reply = approved
            ? (user.Arabic ? $"مؤسستك معتمدة وفعّالة، وعندك {branches.Count} فرع ضمن صلاحيتك." : $"Your organization is approved and active, with {branches.Count} branches in your scope.")
            : (user.Arabic ? "المؤسسة حالياً مش معتمدة وفعّالة، فبعض صفحاتها مقفلة." : "The organization is not currently approved and active, so some of its pages are locked.");
        return With(o, new JsonObject { ["ok"] = true, ["reply"] = reply, ["organization"] = organization, ["role"] = context.MembershipRole, ["branches"] = branches.Count,
            ["permissions"] = JsonSerializer.SerializeToNode(context.Permissions, Web) });
    }

    private async Task<ToolOutcome> VisitorBookings(AssistantUser user, bool today, CancellationToken ct)
    {
        var page = await Get<IBookings>().ListAsync(user.Actor, 1, today ? 50 : 20, ct);
        var ordered = page.Items.OrderBy(b => b.Date).ThenBy(b => b.Time);
        var list = today ? ordered.Where(b => b.Date == Today).Take(10).ToList() : ordered.Where(Active).Take(10).ToList();
        if (!today && list.Count == 0) list = page.Items.Take(10).ToList();
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "bookings", ["staff"] = true,
            ["items"] = new JsonArray(list.Select(b => { var c = BookingCard(b); c["visitor"] = b.VisitorName; c["url"] = null; return (JsonNode)c; }).ToArray()) });
        var ar = user.Arabic;
        var reply = list.Count == 0
            ? (today ? (ar ? "ما في حجوزات اليوم ضمن الفروع اللي بتديرها." : "There are no bookings today in the branches you manage.")
                     : (ar ? "ما في حجوزات ضمن الفروع اللي بتديرها." : "There are no bookings in the branches you manage."))
            : (today ? (ar ? "هاي حجوزات اليوم ضمن الفروع اللي بتديرها." : "These are today's bookings in the branches you manage.")
                     : (ar ? "هاي الحجوزات ضمن صلاحيتك." : "These are the bookings you can see."));
        return With(o, new JsonObject { ["ok"] = true, ["reply"] = reply, ["total"] = page.Total, ["shown"] = list.Count,
            ["bookings"] = new JsonArray(list.Select(b => (JsonNode)BookingSummary(b)).ToArray()) });
    }

    // ------------------------------------------------------------------ organization and admin (read only, scoped by the service itself)
    private async Task<ToolOutcome> Portal(AssistantUser user, string what, CancellationToken ct)
    {
        var portal = Get<IOrganizationPortal>();
        object data = what switch
        {
            "dashboard" => await portal.DashboardAsync(user.Id!, ct),
            "subscription" => await portal.SubscriptionOverviewAsync(user.Id!, ct),
            _ => await portal.SupportAsync(user.Id!, ct)
        };
        return Bounded(data);
    }

    private async Task<ToolOutcome> AdminAudit(CancellationToken ct)
    {
        var page = await Get<Wusool.Application.Communication.IAuditReader>().ListAsync(null, null, 1, 10, ct);
        return Bounded(page.Items.Select(a => new { a.Action, a.EntityType, at = a.Timestamp.ToString("o") }).ToList());
    }

    private async Task<ToolOutcome> AdminActivity(CancellationToken ct)
    {
        var db = Get<Wusool.Infrastructure.Persistence.WusoolDbContext>();
        var rows = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.Set<Wusool.Domain.Schema.Security.SecurityEvent>())
                .Where(e => e.Event.StartsWith("assistant."))
                .OrderByDescending(e => e.OccurredAt).Take(15)
                .Select(e => new { e.Event, e.OccurredAt }), ct);
        return Bounded(rows.Select(r => new { at = r.OccurredAt.ToString("o"), what = r.Event }).ToList());
    }

    /// <summary>Serialises a service result for the model and caps its size so a large payload cannot flood the prompt.</summary>
    private static ToolOutcome Bounded(object data)
    {
        var node = JsonSerializer.SerializeToNode(data, Web);
        var text = node?.ToJsonString() ?? "null";
        if (text.Length > 3500) text = text[..3500];
        return new ToolOutcome { Result = new JsonObject { ["ok"] = true, ["data"] = text } };
    }

    // ------------------------------------------------------------------ confirmations
    private sealed record Pending(string UserId, string Role, string Tool, string Args, DateTimeOffset Expires, string? Workflow = null, long Sequence = 0);

    // The newest confirmation of each workflow, per person. A card that has been replaced (the person changed the time, asked again) is
    // refused even though its token is still valid and unspent. Different workflows (a cancellation and a booking) do not affect each other.
    // Kept in memory: after a restart there is no newer card on record and an older one can still be used once, as before.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> NewestCard = new();
    private static long cardSequence;

    private static string WorkflowOf(string tool, JsonObject args) => tool switch
    {
        "create_booking" => "booking-draft",
        "cancel_booking" or "reschedule_booking" or "arrive" => "change-" + (args["booking"]?.ToString() ?? ""),
        _ => tool
    };

    private ToolOutcome Confirmation(AssistantUser user, string tool, JsonObject args, string title, bool danger, (string Label, string Value)[] lines)
    {
        var expires = clock.GetUtcNow().AddMinutes(ConfirmationMinutes);
        var workflow = WorkflowOf(tool, args);
        var sequence = System.Threading.Interlocked.Increment(ref cardSequence);
        NewestCard[user.Id + "|" + workflow] = sequence;
        var token = Protector.Protect(JsonSerializer.Serialize(new Pending(user.Id!, user.Role, tool, args.ToJsonString(), expires, workflow, sequence)));
        var o = new ToolOutcome();
        o.Cards.Add(new JsonObject { ["type"] = "confirm", ["token"] = token, ["action"] = tool, ["title"] = title, ["danger"] = danger,
            ["lines"] = new JsonArray(lines.Select(l => (JsonNode)new JsonObject { ["label"] = l.Label, ["value"] = l.Value }).ToArray()) });
        return With(o, new JsonObject { ["ok"] = false, ["needs_confirmation"] = true,
            ["message"] = "Nothing has been done yet. A confirmation card is shown; tell the user to confirm it.",
            ["summary"] = string.Join("; ", lines.Select(l => $"{l.Label}: {l.Value}")) });
    }

    /// <summary>How long a confirmation card stays valid. 10 minutes; WUSOOL_CONFIRMATION_MINUTES (0.02-60) lets an end-to-end test run with a short life.</summary>
    internal static readonly double ConfirmationMinutes =
        double.TryParse(Environment.GetEnvironmentVariable("WUSOOL_CONFIRMATION_MINUTES"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var m) ? Math.Clamp(m, 0.02, 60) : 10;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, DateTimeOffset> UsedTokens = new();

    private bool Consume(string token, DateTimeOffset expires)
    {
        var now = clock.GetUtcNow();
        foreach (var old in UsedTokens.Where(t => t.Value < now).Select(t => t.Key).ToList()) UsedTokens.TryRemove(old, out _);
        var key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));
        return UsedTokens.TryAdd(key, expires);
    }

    /// <summary>Runs an action the user confirmed. The reply is written here from the backend result, not by the model.</summary>
    public async Task<(bool Ok, string Message, List<JsonObject> Cards)> ConfirmAsync(AssistantUser user, string token, CancellationToken ct)
    {
        Pending? pending;
        try { pending = JsonSerializer.Deserialize<Pending>(Protector.Unprotect(token)); }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or JsonException or FormatException) { pending = null; }
        if (pending is null || pending.UserId != user.Id || pending.Role != user.Role)
            throw new ResourceFailure(403, "CONFIRMATION_INVALID", "This confirmation does not belong to this account.");
        if (pending.Expires < clock.GetUtcNow())
            throw new ResourceFailure(410, "CONFIRMATION_EXPIRED", "This confirmation expired. Ask again.");
        if (pending.Workflow is not null && NewestCard.TryGetValue(user.Id + "|" + pending.Workflow, out var newest) && newest > pending.Sequence)
            throw new ResourceFailure(409, "CONFIRMATION_SUPERSEDED", "A newer request replaced this one.");
        // A confirmation is single-use: a double click, a retry or a replayed request must not run the action twice.
        if (!Consume(token, pending.Expires))
            throw new ResourceFailure(409, "CONFIRMATION_USED", "This confirmation was already used.");
        var args = JsonNode.Parse(pending.Args)!.AsObject();
        var ar = user.Arabic;
        var cards = new List<JsonObject>();
        if (pending.Tool is "create_booking" or "reschedule_booking")
        {
            if (PassedAppointment(args["date"]!.GetValue<string>(), args["time"]!.GetValue<string>()))
                throw new ResourceFailure(400, "APPOINTMENT_PASSED", "The appointment time has already passed in Jordan.");
        }
        switch (pending.Tool)
        {
            case "create_booking":
            {
                var input =
                    new BookingCreate(args["branch"]!.GetValue<Guid>(), args["service"]!.GetValue<Guid>(), args["date"]!.GetValue<string>(),
                        args["time"]!.GetValue<string>(), args["assistant"]!.GetValue<bool>(), args["purpose"]!.GetValue<string>(), null, TimeZoneId);
                BookingData created;
                try
                {
                    created = await Get<IBookings>().CreateAsync(user.Actor, args["key"]!.GetValue<Guid>(), input, ct);
                }
                catch (ResourceFailure e) when (e.Code is "SERVICE_CAPACITY" or "ASSISTANCE_CAPACITY" or "BOOKING_OVERLAP" or "OUTSIDE_HOURS")
                {
                    var latest = await Availability(user, input.BranchId.ToString(), input.ServiceId.ToString(), input.Date, input.RequiresAssistant, null, ct);
                    var any = latest.Result["free_times"] is JsonArray { Count: > 0 };
                    return (false, any
                        ? (ar ? "هالموعد صار غير متاح. اختار وقت من المواعيد الظاهرة." : "That time became unavailable. Choose from the times shown.")
                        : (ar ? "هالموعد صار غير متاح. أي يوم ثاني بناسبك؟" : "That time became unavailable. What other day works for you?"),
                        latest.Cards);
                }
                cards.Add(BookingResult(created, ar ? "تم الحجز" : "Booking created"));
                return (true, created.Status == "pending"
                    ? (ar ? "تم إرسال طلب الحجز، وهو بانتظار موافقة الفرع." : "Your booking request is waiting for branch approval.")
                    : (ar ? $"تم الحجز يوم {created.Date} الساعة {created.Time}." : $"Booked for {created.Date} at {created.Time}."), cards);
            }
            case "cancel_booking":
            {
                var changed = await Get<IBookings>().ChangeAsync(user.Actor, args["booking"]!.GetValue<Guid>(), args["version"]!.GetValue<Guid>(),
                    new JourneyCommand("cancel", args["reason"]!.GetValue<string>(), args["revision"]!.GetValue<long>(), TimeZoneId), ct);
                cards.Add(BookingResult(changed, ar ? "تم إلغاء الحجز" : "Booking cancelled"));
                return (true, ar ? $"تم إلغاء الحجز {changed.Reference}." : $"Booking {changed.Reference} was cancelled.", cards);
            }
            case "arrive":
            {
                var changed = await Get<IBookings>().ChangeAsync(user.Actor, args["booking"]!.GetValue<Guid>(), args["version"]!.GetValue<Guid>(),
                    new JourneyCommand("arrive", "", args["revision"]!.GetValue<long>(), TimeZoneId), ct);
                cards.Add(BookingResult(changed, ar ? "تم تسجيل الوصول" : "Arrival recorded"));
                return (true, ar ? $"تم تسجيل وصولك لـ{changed.BranchName}." : $"Your arrival at {changed.BranchName} was recorded.", cards);
            }
            case "reschedule_booking":
            {
                var changed = await Get<IBookings>().RescheduleAsync(user.Actor, args["booking"]!.GetValue<Guid>(), args["version"]!.GetValue<Guid>(),
                    new AppointmentEdit(args["branch"]!.GetValue<Guid>(), args["service"]!.GetValue<Guid>(), args["date"]!.GetValue<string>(), args["time"]!.GetValue<string>(),
                        args["assistant"]!.GetValue<bool>(), args["reason"]!.GetValue<string>(), args["revision"]!.GetValue<long>(), TimeZoneId), ct);
                cards.Add(BookingResult(changed, ar ? "تم تغيير الموعد" : "Booking rescheduled"));
                return (true, ar ? $"صار موعد الحجز {changed.Reference} يوم {changed.Date} الساعة {changed.Time}." : $"Booking {changed.Reference} is now on {changed.Date} at {changed.Time}.", cards);
            }
            case "create_support_request":
            {
                var request = await Get<ISupportRequests>().CreateAsync(user.Id!, args["key"]!.GetValue<Guid>(), args["subject"]!.GetValue<string>(), args["description"]!.GetValue<string>(), ct);
                cards.Add(Result(true, ar ? "انبعت طلب الدعم" : "Support request sent", request.Subject, "/user/html/help-support.html"));
                return (true, ar ? "انبعت طلب الدعم، وبتقدر تتابع حالته من صفحة المساعدة والدعم." : "Your support request was sent. You can follow it in Help & Support.", cards);
            }
            default:
                throw new ResourceFailure(400, "CONFIRMATION_INVALID", "Unknown action.");
        }
    }

    private static JsonObject BookingResult(BookingData b, string title)
    {
        var card = Result(true, title, $"{b.BranchName} · {b.Date} · {b.Time}", $"/user/html/visit-details.html?id={b.Id}");
        card["booking"] = BookingCard(b);
        return card;
    }

    public static JsonObject Result(bool ok, string title, string? detail = null, string? url = null) =>
        new() { ["type"] = "result", ["ok"] = ok, ["title"] = title, ["detail"] = detail, ["url"] = url };

    // ------------------------------------------------------------------ helpers
    // The service is scoped to one request, so this only avoids reading the directory twice in the same turn.
    private List<VisitorPlace>? allPlaces;

    private async Task<List<VisitorPlace>> AllPlaces(CancellationToken ct)
    {
        if (allPlaces is not null) return allPlaces;
        var list = new List<VisitorPlace>();
        for (var page = 1; page <= 5; page++)
        {
            var chunk = await Get<IPublicDiscovery>().PlacesAsync(null, page, ct);
            list.AddRange(chunk.Items);
            if (list.Count >= chunk.Total || chunk.Items.Count == 0) break;
        }
        return allPlaces = list;
    }

    private async Task<List<VisitorPlace>> Find(string? query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query)) return (await AllPlaces(ct)).Take(30).ToList();
        query = query.Trim();
        if (Guid.TryParse(query, out var id)) return (await Get<IPublicDiscovery>().PlacesAsync(null, 1, ct, id)).Items.ToList();
        var direct = (await Get<IPublicDiscovery>().PlacesAsync(query.Length > 200 ? query[..200] : query, 1, ct)).Items.ToList();
        if (direct.Count > 0) return direct;
        // Fall back to word matching so "أكاديمية أورنج إربد" finds "Orange Coding Academy - Irbid" style records too.
        var all = await AllPlaces(ct);
        var scored = all.Select(p => (p, score: Score(PlaceText(p), query))).Where(x => x.score > 0).OrderByDescending(x => x.score).ToList();
        // Places that match fewer of the words than the best one are noise ("Orange Irbid" must not also offer every Irbid branch).
        return scored.Where(x => x.score == scored[0].score).Select(x => x.p).ToList();
    }

    private static string PlaceText(VisitorPlace p) => string.Join(' ', p.OrganizationName, p.BranchName, p.City, p.Address, p.Category,
        string.Join(' ', p.Services.Select(s => s.Name)));

    private async Task<(VisitorPlace? Place, ToolOutcome? Failure)> Branch(string? text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text)) return (null, Fail("Which branch? Ask the user.", "missing_branch"));
        var found = await Find(text, ct);
        // One result is only an answer when it matches everything that was said. "Orange Zarqa" must not silently
        // become the Orange branch in Irbid: show it and ask.
        if (found.Count == 1 && (Guid.TryParse(text.Trim(), out _) || MatchesAllWords(PlaceText(found[0]), text))) return (found[0], null);
        if (found.Count > 0)
        {
            var exact = found.Where(p => Normalize(p.BranchName) == Normalize(text) || Normalize(p.OrganizationName + " " + p.BranchName) == Normalize(text)).ToList();
            if (exact.Count == 1) return (exact[0], null);
            var o = PlacesOutcome(new(null, "User", "", false, null, null), found.Take(5).ToList());
            o.Result["ok"] = false; o.Result["needs_choice"] = true;
            o.Result["message"] = found.Count > 1 ? "Several branches match. Ask the user which one."
                : "Only a partial match was found. Ask the user whether they mean this branch.";
            return (null, o);
        }
        var none = Fail("No published branch matches.", "branch_not_found");
        return (null, none);
    }

    private static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s.ToLowerInvariant())
        {
            if (ch is >= 'ً' and <= 'ٟ' or 'ـ') continue;
            sb.Append(ch switch { 'أ' or 'إ' or 'آ' => 'ا', 'ة' => 'ه', 'ى' => 'ي', 'ؤ' => 'و', 'ئ' => 'ي', '-' or '—' or '_' or ',' or '،' or '.' => ' ', _ => ch });
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static readonly HashSet<string> StopWords = ["في", "من", "على", "فرع", "ب", "the", "of", "branch", "at", "in", "and", "و"];

    // The same name as people say it in Arabic and as records may store it in English, and the other way round.
    private static readonly string[][] Aliases =
    [
        ["اورنج", "اورانج", "orange"], ["زين", "zain"], ["امنيه", "umniah"], ["اتحاد", "etihad"], ["اربد", "irbid"], ["عمان", "amman"],
        ["زرقا", "زرقاء", "zarqa"], ["عقبه", "aqaba"], ["سلط", "salt"], ["مادبا", "madaba"], ["كرك", "karak"], ["جرش", "jerash"],
        ["بنك", "مصرف", "bank"], ["اكاديميه", "academy"], ["بريد", "post"], ["مستشفي", "hospital"], ["جامعه", "university"]
    ];

    private static IEnumerable<string[]> QueryWords(string query) => Normalize(query).Split(' ')
        .Where(w => w.Length >= 3 && !StopWords.Contains(w))
        .Select(word =>
        {
            // Arabic attaches "in/the/for" to the word: بإربد، بالزرقاء، للبنك.
            var forms = new List<string> { word };
            foreach (var prefix in new[] { "بال", "وال", "لل", "ال", "ب" })
                if (word.StartsWith(prefix, StringComparison.Ordinal) && word.Length - prefix.Length >= 3)
                    forms.Add(word[prefix.Length..]);
            foreach (var group in Aliases)
                if (group.Any(forms.Contains)) forms.AddRange(group);
            return forms.Distinct().ToArray();
        });

    private static bool Contains(string normalized, string[] forms) => forms.Any(f => normalized.Contains(f, StringComparison.Ordinal));

    internal static int Score(string haystack, string query)
    {
        var h = Normalize(haystack);
        return QueryWords(query).Count(forms => Contains(h, forms));
    }

    internal static bool MatchesAllWords(string haystack, string query)
    {
        var h = Normalize(haystack);
        return QueryWords(query).All(forms => Contains(h, forms));
    }

    private static bool Matches(string haystack, string query) => Score(haystack, query) > 0 || Normalize(haystack).Contains(Normalize(query), StringComparison.Ordinal);

    private static double Distance(double lat1, double lon1, double lat2, double lon2)
    {
        static double Rad(double d) => d * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Rad(lat2 - lat1) / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(Rad(lon2 - lon1) / 2), 2);
        return 6371 * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static bool ValidDate(string? d) => DateOnly.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    private static bool ValidTime(string? t) => TimeOnly.TryParseExact(t, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static string? Text(JsonObject args, string key) =>
        args[key] is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    private static bool? Bool(JsonObject args, string key) => args[key] switch
    {
        JsonValue v when v.TryGetValue<bool>(out var b) => b,
        JsonValue v when v.TryGetValue<string>(out var s) && bool.TryParse(s, out var b) => b,
        _ => null
    };

    private static IEnumerable<JsonNode> Items(JsonNode? data) => data switch
    {
        JsonArray a => a.OfType<JsonNode>(),
        JsonObject o when o["items"] is JsonArray a => a.OfType<JsonNode>(),
        _ => []
    };

    private static JsonNode? Trim(JsonNode? node, int max)
    {
        if (node is null) return null;
        var text = node.ToJsonString();
        return text.Length <= max ? node.DeepClone() : JsonValue.Create(text[..max] + "…");
    }

    private async Task<ToolOutcome> History(AssistantUser user, CancellationToken ct)
    {
        var db = Get<Wusool.Infrastructure.Persistence.WusoolDbContext>();
        var rows = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AsNoTracking(db.Set<Wusool.Domain.Schema.Security.SecurityEvent>())
                .Where(e => e.UserId == user.Id && e.Event.StartsWith("assistant."))
                .OrderByDescending(e => e.OccurredAt).Take(12)
                .Select(e => new { e.Event, e.OccurredAt }), ct);
        var items = new JsonArray();
        foreach (var r in rows)
        {
            var parts = r.Event.Split('.', 4);
            items.Add(new JsonObject { ["at"] = r.OccurredAt.ToString("o"), ["kind"] = parts.ElementAtOrDefault(1), ["tool"] = parts.ElementAtOrDefault(2), ["outcome"] = parts.ElementAtOrDefault(3) });
        }
        var o = new ToolOutcome { Result = new JsonObject { ["ok"] = true, ["count"] = rows.Count } };
        o.Cards.Add(new JsonObject { ["type"] = "history", ["items"] = items });
        return o;
    }

    private static ToolOutcome ClientText(AssistantUser user, string type, string key, string? value, int max)
    {
        value = new string((value ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (value.Length == 0 || value.Length > max) return Fail($"{key} must be 1-{max} characters.", "invalid_input");
        return Action(new JsonObject { ["type"] = type, [key] = value }, "Sent to the page; the page reports if it could not find it.");
    }

    private static ToolOutcome FillField(string? label, string? value)
    {
        label = new string((label ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        value = new string((value ?? "").Where(c => !char.IsControl(c) || c == (char)10).ToArray()).Trim();
        if (label.Length is 0 or > 60 || value.Length is 0 or > 300) return Fail("A label (up to 60) and a value (up to 300 characters) are required.", "invalid_input");
        return Action(new JsonObject { ["type"] = "fillField", ["label"] = label, ["value"] = value }, "Sent to the page; the page reports if the field was not found or is protected. The form is not submitted.");
    }

    private static ToolOutcome Action(JsonObject action, string note)
    {
        var o = new ToolOutcome { Result = new JsonObject { ["ok"] = true, ["note"] = note } };
        o.Actions.Add(action);
        return o;
    }

    private static ToolOutcome Fail(string message, string code, bool signIn = false)
    {
        var o = new ToolOutcome { Result = new JsonObject { ["ok"] = false, ["error"] = code, ["message"] = message } };
        if (signIn) o.Cards.Add(new JsonObject { ["type"] = "signIn", ["url"] = "/visitor/html/login.html" });
        return o;
    }

    private static ToolOutcome With(ToolOutcome o, JsonObject result)
    {
        foreach (var (k, v) in result) o.Result[k] = v?.DeepClone();
        return o;
    }

    private static void Copy(ToolOutcome from, ToolOutcome to)
    {
        foreach (var (k, v) in from.Result) to.Result[k] = v?.DeepClone();
        to.Cards.AddRange(from.Cards); to.Actions.AddRange(from.Actions); to.Memory.AddRange(from.Memory);
    }
}
