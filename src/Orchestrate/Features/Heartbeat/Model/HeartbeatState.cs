namespace Orchestrate.Features.Heartbeat;

// the run state written to heartbeat.js. property order is the on-disk order, do not sort it
public sealed class HeartbeatState
{
    public int Version { get; set; } = 1;
    public string RunId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public int TotalTasks { get; set; }
    public int TimeBudgetMinutes { get; set; }
    public int StaleAfterSeconds { get; set; }
    public long? TokenBudget { get; set; }
    public long? TokensUsed { get; set; }
    public string? UsageSource { get; set; }
    public DateTimeOffset? UsageUpdatedAt { get; set; }
    public Dictionary<string, long> UsageTotals { get; set; } = new(StringComparer.Ordinal);
    public List<string> UsageSampleIds { get; set; } = new();
    public Dictionary<string, long> UsageSeriesTotals { get; set; } = new(StringComparer.Ordinal);
    public string? BoundSessionId { get; set; }
    public DateTimeOffset? LastProbeAt { get; set; }
    public string? LastProbeSessionId { get; set; }
    public DateTimeOffset? LastHookAt { get; set; }
    public string HookState { get; set; } = "waiting";
    public List<HeartbeatEvent> Events { get; set; } = new();
    public HeartbeatSnapshot? Snapshot { get; set; }
    public string? DashboardHash { get; set; }
}

public sealed class HeartbeatEvent
{
    public string Task { get; set; } = "";
    public string Status { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset At { get; set; }
}
