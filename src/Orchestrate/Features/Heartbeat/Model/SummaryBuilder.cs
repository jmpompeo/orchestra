namespace Orchestrate.Features.Heartbeat;

// pure: state plus a clock reading in, summary out
static class SummaryBuilder
{
    const int FAILURES_BEFORE_STOP = 2;

    public static HeartbeatSummary Create(HeartbeatState state, DateTimeOffset now)
    {
        var latest = state.Events.GroupBy(x => x.Task, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Last().Status, StringComparer.Ordinal);
        var done = latest.Values.Count(x => x == "finished");
        var blocked = latest.Where(x => x.Value == "blocked").Select(x => x.Key).Order(StringComparer.Ordinal).ToArray();
        var failureGroups = state.Events.Where(x => x.Status == "failed")
            .GroupBy(x => (x.Task, x.Reason)).ToArray();
        var failures = failureGroups.GroupBy(x => x.Key.Task, StringComparer.Ordinal)
            .ToDictionary(x => x.Key, x => x.Sum(group => group.Count()), StringComparer.Ordinal);
        var stale = state.HookState == "active" && state.LastHookAt is not null && (now - state.LastHookAt.Value).TotalSeconds > state.StaleAfterSeconds;
        var timeOver = state.StartedAt is not null && (now - state.StartedAt.Value).TotalMinutes >= state.TimeBudgetMinutes;
        var tokensOver = state.TokenBudget is not null && state.TokensUsed is not null && state.TokensUsed >= state.TokenBudget;
        var repeatedFailure = failureGroups.Any(x => x.Count() >= FAILURES_BEFORE_STOP);
        return new HeartbeatSummary(
            state.RunId, state.TotalTasks, done, Math.Max(0, state.TotalTasks - done), blocked,
            state.StartedAt is null ? 0 : (long)Math.Max(0, (now - state.StartedAt.Value).TotalSeconds),
            state.CreatedAt, state.StartedAt, state.BoundSessionId, state.LastProbeAt, state.LastProbeSessionId,
            state.LastHookAt, state.HookState,
            state.StaleAfterSeconds, stale, timeOver, tokensOver,
            state.Snapshot,
            state.Snapshot is not null && (now - state.Snapshot.UpdatedAt).TotalSeconds > state.StaleAfterSeconds,
            state.TokensUsed, state.TokenBudget, state.UsageSource, state.UsageUpdatedAt, failures,
            timeOver || tokensOver || repeatedFailure, state.Events.Count);
    }
}
