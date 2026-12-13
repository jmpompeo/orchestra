namespace Orchestrate.Features.Heartbeat;

// a full report is replaced atomically. hook, usage and task writes never restamp its evidence.
// the type names stay as they were, the legacy json error messages quote them
public sealed class HeartbeatSnapshot
{
    public required string Outcome { get; set; }
    public required string Phase { get; set; }
    public required string Current { get; set; }
    public required string Next { get; set; }
    public required string[] Changes { get; set; }
    public required SnapshotTask[] Tasks { get; set; }
    public required SnapshotAction? Action { get; set; }
    public required string Implementation { get; set; }
    public required string Validation { get; set; }
    public required string OutcomeStatus { get; set; }
    public required string OutcomeEvidence { get; set; }
    public string Source { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SnapshotTask
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string State { get; set; }
    public required string Evidence { get; set; }
}

public sealed class SnapshotAction
{
    public required string Needed { get; set; }
    public required string Blocks { get; set; }
}
