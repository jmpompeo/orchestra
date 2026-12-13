namespace Orchestrate.Features.Heartbeat;

static class UsageVerb
{
    public static int Run(HeartbeatContext ctx, string file, HeartbeatArgs args)
    {
        var source = args.Require("source");
        var sessionId = args.Require("session-id");
        var tokens = args.NonnegativeLong("tokens-used");
        UsageRecorder.RecordAbsolute(ctx, file, source, sessionId, tokens);
        return 0;
    }
}
