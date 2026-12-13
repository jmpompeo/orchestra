namespace Orchestrate.Features.Heartbeat;

// the locked read, apply, write cycle behind `usage` and the collectors
static class UsageRecorder
{
    public static void RecordAbsolute(HeartbeatContext ctx, string file, string source, string sessionId, long tokens) =>
        Record(ctx, file, source, sessionId, tokens, sampleId: null);

    public static void RecordDelta(HeartbeatContext ctx, string file, string source, string sessionId, long tokens, string sampleId) =>
        Record(ctx, file, source, sessionId, tokens, sampleId);

    static void Record(HeartbeatContext ctx, string file, string source, string sessionId, long tokens, string? sampleId)
    {
        if (!UsageLedger.Sources.Contains(source, StringComparer.Ordinal))
        {
            throw new ArgumentException("Unknown usage source.");
        }

        if (!Validation.ValidRunId(sessionId))
        {
            throw new ArgumentException("Usage requires a valid session ID.");
        }

        if (tokens < 0)
        {
            throw new ArgumentException("Usage must be nonnegative.");
        }

        if (sampleId is not null && !Validation.ValidRunId(sampleId))
        {
            throw new ArgumentException("Usage requires a valid sample ID.");
        }

        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        if (!string.Equals(state.BoundSessionId, sessionId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Usage session does not match the bound run session.");
        }

        var changed = sampleId is null
            ? UsageLedger.ApplyAbsolute(state, source, sessionId, tokens, ctx.Now)
            : UsageLedger.ApplyDelta(state, source, sessionId, tokens, sampleId, ctx.Now);
        if (changed)
        {
            HeartbeatStore.Write(file, state, overwrite: true);
        }
    }

    public static void RecordClaudeBatch(HeartbeatContext ctx, string file, string sessionId, IReadOnlyList<ClaudeUsageSample> samples)
    {
        if (!Validation.ValidRunId(sessionId))
        {
            throw new ArgumentException("Usage requires a valid session ID.");
        }

        if (samples.Count == 0)
        {
            return;
        }

        foreach (var sample in samples)
        {
            if (sample.SessionId != sessionId || !Validation.ValidRunId(sample.SeriesId) || sample.Tokens < 0)
            {
                throw new ArgumentException("Claude usage batch contains an invalid series.");
            }
        }

        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        if (state.BoundSessionId != sessionId)
        {
            throw new InvalidOperationException("Usage session does not match the bound run session.");
        }

        UsageLedger.ApplyClaudeSeries(state, sessionId, samples, ctx.Now);
        HeartbeatStore.Write(file, state, overwrite: true);
    }
}
