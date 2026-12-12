using Microsoft.Extensions.Caching.Memory;

namespace Wusool.Web.AI;

public sealed class TicketGuideMemory : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 256 });
    private readonly object writeLock = new();

    public readonly record struct Visit(string UserId, Guid BookingId, DateTimeOffset VerifiedAt);
    public sealed record Observation(string Description, string ImageHash, DateTimeOffset CapturedAt, string Language);

    public Observation? Read(Visit visit, string imageHash, string language)
    {
        var observation = cache.Get<Observation>(visit);
        return observation?.Language == language && observation.ImageHash != imageHash ? observation : null;
    }

    public void Remember(Visit visit, Observation observation)
    {
        lock (writeLock)
        {
            var previous = cache.Get<Observation>(visit);
            if (previous is not null &&
                (previous.CapturedAt >= observation.CapturedAt || previous.ImageHash == observation.ImageHash))
                return;

            cache.Set(visit, observation, new MemoryCacheEntryOptions
            {
                Size = 1,
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(20)
            });
        }
    }

    public void Dispose() => cache.Dispose();
}
