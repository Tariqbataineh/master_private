using System.Collections.Concurrent;

namespace Wusool.Web.AI.Assistant;

/// <summary>
/// What this web process has actually counted since it started, for the administrator's monitoring panel.
/// Counts and names of fixed outcomes only: never what a user said, was shown, or who they are.
/// </summary>
public static class AssistantMetrics
{
    private static readonly ConcurrentDictionary<string, long> Counts = new();
    private static readonly ConcurrentDictionary<string, DateTimeOffset> Seen = new();
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromMinutes(15);
    public static DateTimeOffset Since { get; } = DateTimeOffset.UtcNow;

    public static void Add(string name, long amount = 1)
    {
        if (amount > 0) Counts.AddOrUpdate(name, amount, (_, total) => total + amount);
    }

    public static IReadOnlyDictionary<string, long> Snapshot() => new SortedDictionary<string, long>(Counts.ToDictionary(x => x.Key, x => x.Value));

    /// <summary>Remembers that this signed-in account used the assistant. The id never leaves the process.</summary>
    public static void Touch(string? userId, DateTimeOffset now)
    {
        if (userId is null) return;
        Seen[userId] = now;
        if (Seen.Count > 5000) Prune(now);
    }

    public static int Active(DateTimeOffset now)
    {
        Prune(now);
        return Seen.Count;
    }

    private static void Prune(DateTimeOffset now)
    {
        foreach (var (key, at) in Seen)
            if (now - at > ActiveWindow) Seen.TryRemove(key, out _);
    }
}

/// <summary>
/// Stops calling the local AI service for a short while after repeated failures, so a stopped or hung service
/// answers users at once with the built-in help instead of making every request wait for its own timeout.
/// One request is let through after the pause to find out whether the service is back.
/// </summary>
public sealed class CircuitBreaker(TimeProvider clock, int failuresToOpen = 3, TimeSpan? pause = null)
{
    private readonly object gate = new();
    private readonly TimeSpan wait = pause ?? TimeSpan.FromSeconds(15);
    private int failures;
    private DateTimeOffset openUntil;
    private bool probing;

    public string State
    {
        get { lock (gate) return failures < failuresToOpen ? "closed" : clock.GetUtcNow() < openUntil ? "open" : "half-open"; }
    }

    public bool TryEnter()
    {
        lock (gate)
        {
            if (failures < failuresToOpen) return true;
            if (clock.GetUtcNow() < openUntil || probing) return false;
            probing = true;
            return true;
        }
    }

    public void Succeeded()
    {
        lock (gate) { failures = 0; probing = false; }
    }

    public void Failed()
    {
        lock (gate)
        {
            probing = false;
            if (failures < failuresToOpen) failures++;
            if (failures >= failuresToOpen) openUntil = clock.GetUtcNow() + wait;
        }
    }

    /// <summary>The caller gave up before an answer: that says nothing about the service.</summary>
    public void Abandoned()
    {
        lock (gate) probing = false;
    }
}
