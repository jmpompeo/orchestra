namespace Orchestrate.Shared.Plan;

// one file an install or project init wants to put on disk. Mergeable files carry a managed block
public sealed record PlannedFile(string Source, string Destination, byte[] Content, bool Mergeable = false);
