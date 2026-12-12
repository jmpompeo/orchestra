namespace Orchestrate.Features.Heartbeat;

// pure shape checks for the state file and report snapshots
static class Validation
{
    const int MAX_ID_LENGTH = 128;
    const int MAX_TEXT_LENGTH = 4096;

    public static bool ValidRunId(string? runId) =>
        !string.IsNullOrWhiteSpace(runId) && runId.Length <= MAX_ID_LENGTH && !runId.Any(char.IsControl);

    public static bool Text(string? value, int max = MAX_TEXT_LENGTH, bool empty = false) =>
        value is not null && value.Length <= max && (empty || !string.IsNullOrWhiteSpace(value));

    public static bool ValidSnapshot(HeartbeatSnapshot report, bool recorded) =>
        Text(report.Outcome) && Text(report.Current) && Text(report.Next) &&
        report.Phase is "pending" or "progressing" or "validating" or "retrying" or "blocked" or "awaiting-input" or "resumed" or "completed" &&
        report.Changes is { Length: <= 30 } && report.Changes.All(x => Text(x)) &&
        report.Tasks is { Length: > 0 and <= 200 } && report.Tasks.All(x => x is not null &&
            ValidRunId(x.Id) && Text(x.Name, 256) &&
            x.State is "pending" or "in-progress" or "implemented" or "verified" &&
            Text(x.Evidence, empty: x.State == "pending")) &&
        report.Tasks.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() == report.Tasks.Length &&
        (report.Action is null || Text(report.Action.Needed) && Text(report.Action.Blocks)) &&
        (report.Phase is not ("blocked" or "awaiting-input") || report.Action is not null) &&
        report.Implementation is "pending" or "in-progress" or "complete" &&
        report.Validation is "pending" or "in-progress" or "passed" or "failed" &&
        report.OutcomeStatus is "unverified" or "achieved" or "not-achieved" &&
        Text(report.OutcomeEvidence, empty: report.OutcomeStatus == "unverified") &&
        (report.Phase != "completed" || report.Implementation == "complete" && report.Validation == "passed" && report.Action is null && report.Tasks.All(x => x.State == "verified")) &&
        (!recorded || Text(report.Source, 256) && report.UpdatedAt != default);

    public static bool ValidState(HeartbeatState state) =>
        state.Version == 1 && ValidRunId(state.RunId) && state.CreatedAt != default &&
        state.TotalTasks > 0 && state.TimeBudgetMinutes > 0 && state.StaleAfterSeconds > 0 &&
        (state.TokenBudget is null || state.TokenBudget > 0) &&
        (state.TokensUsed is null || state.TokensUsed >= 0) &&
        state.UsageTotals is not null && state.UsageTotals.Values.All(x => x >= 0) &&
        state.UsageSampleIds is not null &&
        state.UsageSeriesTotals is not null && state.UsageSeriesTotals.Values.All(x => x >= 0) &&
        (state.StartedAt is null || state.StartedAt >= state.CreatedAt) &&
        (state.BoundSessionId is null || ValidRunId(state.BoundSessionId)) &&
        (state.LastProbeSessionId is null || ValidRunId(state.LastProbeSessionId)) &&
        (state.HookState is "waiting" or "active" or "stopped") && state.Events is not null &&
        (state.Snapshot is null || ValidSnapshot(state.Snapshot, recorded: true));
}
