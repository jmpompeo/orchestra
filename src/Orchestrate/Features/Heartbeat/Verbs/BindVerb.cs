namespace Orchestrate.Features.Heartbeat;

static class BindVerb
{
    public static int Run(string file, HeartbeatArgs args)
    {
        var bindSessionId = args.Require("session-id");
        if (!Validation.ValidRunId(bindSessionId))
        {
            throw new ArgumentException("--session-id must be a nonempty ID of at most 128 characters.");
        }

        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        var replace = args.Has(VerbRules.REPLACE);
        if (args.TryGet("expected-session-id", out var expectedSessionId))
        {
            if (!replace || !Validation.ValidRunId(expectedSessionId))
            {
                throw new ArgumentException("--expected-session-id requires --replace and a valid ID.");
            }

            if (!string.Equals(state.BoundSessionId, expectedSessionId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Heartbeat binding changed since the previous session check.");
            }
        }
        if (state.BoundSessionId is not null && !string.Equals(state.BoundSessionId, bindSessionId, StringComparison.Ordinal) && !replace)
        {
            throw new InvalidOperationException("Heartbeat run is already bound to a different session.");
        }

        if (state.BoundSessionId is null || replace)
        {
            state.BoundSessionId = bindSessionId;
            state.LastHookAt = null;
            state.HookState = "waiting";
            HeartbeatStore.Write(file, state, overwrite: true);
        }
        return 0;
    }
}
