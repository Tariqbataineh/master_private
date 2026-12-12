using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wusool.Application.Catalog;
using Wusool.Domain.Schema.Administration;
using Wusool.Domain.Schema.Catalog;
using Wusool.Web.AI;
namespace Wusool.Web.Controllers.Api;

// The accessibility readiness score has no built-in weights: it stays "unconfigured" until an admin publishes a policy here.
// Every publication is a new numbered version, so the policy behind an earlier score stays on record.
public sealed partial class AdminOperationsController
{
 private const string ReadinessResource = "branch-readiness", ReadinessKey = "global";
 private static readonly JsonSerializerOptions ReadinessJson = new(JsonSerializerDefaults.Web);

 [HttpGet("/api/admin/ai/readiness-policy")]
 public Task<IActionResult> ReadinessPolicyState(CancellationToken ct) => Run(async () => await ReadinessView(await LatestReadiness(ct), ct));

 [HttpPut("/api/admin/ai/readiness-policy"), RequestSizeLimit(65536)]
 public Task<IActionResult> PublishReadinessPolicy(JsonElement body, CancellationToken ct) => Run(async () =>
 {
  var input = ManagementController.Input<ReadinessPolicy>(body);
  BranchReadiness.Validate(input);
  var create = Request.Headers.IfNoneMatch == "*" && Request.Headers.IfMatch.Count == 0;
  Guid? expected = create ? null : Expected();
  await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
  var facilities = input.Criteria.Where(c => c.Key.StartsWith("facility:", StringComparison.Ordinal)).Select(c => Guid.Parse(c.Key[9..])).Distinct().ToArray();
  if (await db.Set<AccessibilityFeature>().CountAsync(f => facilities.Contains(f.Id), ct) != facilities.Length)
   throw Invalid("A facility criterion names a facility that does not exist.");
  var latest = await LatestReadiness(ct);
  if (create ? latest != null : latest == null || latest.Version != expected)
   throw new ResourceFailure(412, "CONFLICT", "The readiness policy changed. Reload it.");
  var now = DateTimeOffset.UtcNow;
  var row = new ConfigurationVersion
  {
   ResourceType = ReadinessResource, ResourceKey = ReadinessKey, Number = (latest?.Number ?? 0) + 1, State = "published",
   AuthorId = Actor, PublishedAt = now, DefinitionJson = JsonSerializer.Serialize(input, ReadinessJson)
  };
  db.Add(row);
  Audit("publish-readiness-policy", ReadinessResource, row.Id.ToString());
  await db.SaveChangesAsync(ct);
  await tx.CommitAsync(ct);
  return await ReadinessView(row, ct);
 });

 private Task<ConfigurationVersion?> LatestReadiness(CancellationToken ct) => db.Set<ConfigurationVersion>().AsNoTracking()
  .Where(v => v.ResourceType == ReadinessResource && v.ResourceKey == ReadinessKey)
  .OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);

 private async Task<object> ReadinessView(ConfigurationVersion? row, CancellationToken ct) => new
 {
  exists = row != null,
  version = row?.Version,
  number = row?.Number,
  publishedAt = row?.PublishedAt,
  criteria = row == null ? [] : JsonSerializer.Deserialize<ReadinessPolicy>(row.DefinitionJson, ReadinessJson)!.Criteria,
  facilities = await db.Set<AccessibilityFeature>().AsNoTracking().OrderBy(f => f.Code).Select(f => new { f.Id, f.Code, f.Name }).ToListAsync(ct)
 };
}
