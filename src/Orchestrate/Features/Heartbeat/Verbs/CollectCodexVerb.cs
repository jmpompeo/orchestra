using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

// reads Codex JSONL on stdin: app-server token notifications, or `codex exec --json` turn events
static class CollectCodexVerb
{
    const int MAX_LINE_LENGTH = 1024 * 1024;
    const int MAX_STREAM_ID_LENGTH = 100;

    public static int Run(HeartbeatContext ctx, string file, HeartbeatArgs args)
    {
        var expectedSessionId = args.Get("session-id");
        if (expectedSessionId is not null && !Validation.ValidRunId(expectedSessionId))
        {
            throw new ArgumentException("--session-id must be a valid ID.");
        }

        var streamId = args.Get("stream-id");
        if (streamId is not null && (!Validation.ValidRunId(streamId) || streamId.Length > MAX_STREAM_ID_LENGTH))
        {
            throw new ArgumentException("--stream-id must be a valid ID of at most 100 characters.");
        }

        string? observedSessionId = null;
        var turnNumber = 0;
        var turnPending = false;
        string? line;
        while ((line = ctx.Env.In.ReadLine()) is not null)
        {
            if (line.Length > MAX_LINE_LENGTH)
            {
                throw new ArgumentException("Codex event exceeds 1 MiB.");
            }

            using JsonDocument document = ParseLine(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (root.TryGetProperty("method", out var method) && method.ValueKind == JsonValueKind.String &&
                method.GetString() == "thread/tokenUsage/updated" &&
                root.TryGetProperty("params", out var parameters) && parameters.ValueKind == JsonValueKind.Object &&
                parameters.TryGetProperty("threadId", out var threadId) && threadId.ValueKind == JsonValueKind.String &&
                parameters.TryGetProperty("tokenUsage", out var usage) && usage.ValueKind == JsonValueKind.Object &&
                usage.TryGetProperty("total", out var total) && total.ValueKind == JsonValueKind.Object &&
                total.TryGetProperty("totalTokens", out var count) && count.ValueKind == JsonValueKind.Number &&
                count.TryGetInt64(out var totalTokens) && totalTokens >= 0)
            {
                var id = threadId.GetString()!;
                if (expectedSessionId is null || id == expectedSessionId)
                {
                    UsageRecorder.RecordAbsolute(ctx, file, "codex-app-server", id, totalTokens);
                }

                continue;
            }
            if (!root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            if (type.GetString() == "thread.started" && root.TryGetProperty("thread_id", out var startedId) && startedId.ValueKind == JsonValueKind.String)
            {
                observedSessionId = startedId.GetString();
                if (expectedSessionId is not null && observedSessionId != expectedSessionId)
                {
                    throw new InvalidOperationException("Codex stream belongs to a different session.");
                }

                if (observedSessionId is not null)
                {
                    BindObservedSession(file, observedSessionId);
                }

                turnPending = true;
                continue;
            }
            if (type.GetString() == "turn.started")
            {
                turnPending = true;
                continue;
            }
            if (type.GetString() == "turn.failed")
            {
                throw new InvalidOperationException("Codex exec turn failed.");
            }

            if (type.GetString() == "turn.completed" && root.TryGetProperty("usage", out var turnUsage) && turnUsage.ValueKind == JsonValueKind.Object)
            {
                var sessionId = observedSessionId ?? throw new InvalidOperationException("Codex usage arrived before thread.started.");
                if (streamId is null)
                {
                    throw new ArgumentException("Codex exec usage requires a unique --stream-id for this invocation.");
                }

                var input = ReadNonnegativeCount(turnUsage, "input_tokens");
                var output = ReadNonnegativeCount(turnUsage, "output_tokens");
                if (output > long.MaxValue - input)
                {
                    throw new ArgumentException("Codex token usage would overflow.");
                }

                UsageRecorder.RecordDelta(ctx, file, "codex-exec", sessionId, input + output, $"{streamId}-turn-{++turnNumber}");
                turnPending = false;
            }
        }
        if (turnPending || (streamId is not null && turnNumber == 0))
        {
            throw new InvalidOperationException("Codex exec stream ended before a completed turn with usage.");
        }

        return 0;
    }

    static JsonDocument ParseLine(string line)
    {
        try { return JsonDocument.Parse(line); }
        catch (JsonException) { throw new ArgumentException("Codex stream contains invalid JSON."); }
    }

    static long ReadNonnegativeCount(JsonElement usage, string property)
    {
        if (!usage.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var count) || count < 0)
        {
            throw new ArgumentException($"Codex usage is missing {property}.");
        }

        return count;
    }

    // the first thread.started in a stream binds an unbound run
    static void BindObservedSession(string file, string sessionId)
    {
        if (!Validation.ValidRunId(sessionId))
        {
            throw new ArgumentException("Codex stream has an invalid session ID.");
        }

        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        if (state.BoundSessionId is not null && state.BoundSessionId != sessionId)
        {
            throw new InvalidOperationException("Codex stream belongs to a different bound session.");
        }

        if (state.BoundSessionId is null)
        {
            state.BoundSessionId = sessionId;
            HeartbeatStore.Write(file, state, overwrite: true);
        }
    }
}
