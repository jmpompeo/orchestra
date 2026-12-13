using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

// stamps liveness from a native hook payload on stdin. the payload itself is never stored
static class HookVerb
{
    public static int Run(HeartbeatContext ctx, string file)
    {
        var (hookEvent, sessionId) = ReadHookEvent(ctx.Env.In);
        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        if (state.BoundSessionId is null)
        {
            state.LastProbeAt = ctx.Now;
            state.LastProbeSessionId = sessionId;
        }
        else if (string.Equals(state.BoundSessionId, sessionId, StringComparison.Ordinal))
        {
            state.LastHookAt = ctx.Now;
            state.HookState = hookEvent == "Stop" ? "stopped" : "active";
        }
        else
        {
            return 0;
        }

        HeartbeatStore.Write(file, state, overwrite: true);
        return 0;
    }

    static (string Event, string SessionId) ReadHookEvent(TextReader input)
    {
        var text = input.ReadToEnd();
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Hook input must be a JSON object.");
            }

            if (!document.RootElement.TryGetProperty("session_id", out var sessionValue) || sessionValue.ValueKind != JsonValueKind.String || !Validation.ValidRunId(sessionValue.GetString()))
            {
                throw new ArgumentException("Hook input requires a valid session_id.");
            }

            var sessionId = sessionValue.GetString()!;
            foreach (var name in new[] { "hook_event_name", "hookEventName", "event" })
            {
                if (document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    var hookEvent = value.GetString();
                    if (hookEvent is "PostToolUse" or "Stop")
                    {
                        return (hookEvent, sessionId);
                    }
                }
            }
        }
        catch (JsonException) { throw new ArgumentException("Hook input must be valid JSON."); }
        throw new ArgumentException("Hook event must be PostToolUse or Stop.");
    }
}
