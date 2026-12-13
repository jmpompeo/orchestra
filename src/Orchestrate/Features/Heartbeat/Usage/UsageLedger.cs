namespace Orchestrate.Features.Heartbeat;

// pure usage math on the state. callers hold the lock and write the file when a call returns true
static class UsageLedger
{
    public static readonly string[] Sources = ["codex-app-server", "codex-exec", "codex-goal", "claude-otel", "cursor-sdk"];

    public const string CLAUDE_SOURCE = "claude-otel";

    // a delayed or repeated absolute snapshot cannot lower usage, so nothing changes and nothing is written
    public static bool ApplyAbsolute(HeartbeatState state, string source, string sessionId, long tokens, DateTimeOffset now)
    {
        CheckSource(state, source);
        state.UsageSource = source;
        var prior = state.UsageTotals.GetValueOrDefault(sessionId);
        if (tokens < prior)
        {
            return false;
        }

        state.UsageTotals[sessionId] = tokens;
        Finish(state, state.UsageTotals.Values, now);
        return true;
    }

    // a delta counts once per sample id
    public static bool ApplyDelta(HeartbeatState state, string source, string sessionId, long tokens, string sampleId, DateTimeOffset now)
    {
        CheckSource(state, source);
        state.UsageSource = source;
        var key = sessionId + ":" + sampleId;
        if (state.UsageSampleIds.Contains(key, StringComparer.Ordinal))
        {
            return false;
        }

        state.UsageSampleIds.Add(key);
        var prior = state.UsageTotals.GetValueOrDefault(sessionId);
        if (tokens > long.MaxValue - prior)
        {
            throw new ArgumentException("Usage total would overflow.");
        }

        state.UsageTotals[sessionId] = prior + tokens;
        Finish(state, state.UsageTotals.Values, now);
        return true;
    }

    public static void ApplyClaudeSeries(HeartbeatState state, string sessionId, IReadOnlyList<ClaudeUsageSample> samples, DateTimeOffset now)
    {
        if (state.UsageSource is not null && state.UsageSource != CLAUDE_SOURCE)
        {
            throw new InvalidOperationException("Run usage is already measured by a different source.");
        }

        state.UsageSource = CLAUDE_SOURCE;
        foreach (var sample in samples)
        {
            var key = sessionId + ":" + sample.SeriesId;
            state.UsageSeriesTotals[key] = Math.Max(state.UsageSeriesTotals.GetValueOrDefault(key), sample.Tokens);
        }
        Finish(state, state.UsageSeriesTotals.Values, now);
    }

    static void CheckSource(HeartbeatState state, string source)
    {
        if (state.UsageSource is not null && state.UsageSource != source)
        {
            throw new InvalidOperationException("Run usage is already measured by a different source.");
        }
    }

    static void Finish(HeartbeatState state, IEnumerable<long> totals, DateTimeOffset now)
    {
        state.TokensUsed = Sum(totals);
        state.UsageUpdatedAt = now;
    }

    public static long Sum(IEnumerable<long> values)
    {
        long sum = 0;
        foreach (var value in values)
        {
            if (value < 0 || value > long.MaxValue - sum)
            {
                throw new ArgumentException("Usage total would overflow.");
            }

            sum += value;
        }
        return sum;
    }
}
