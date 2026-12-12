using System.Net;

namespace Orchestrate.Features.Heartbeat;

static class CollectClaudeVerb
{
    const int MAX_PORT = 65535;

    // runs until the token is cancelled. the receiver is a local observer, the native Claude session stays independent
    public static int Run(HeartbeatContext ctx, string file, HeartbeatArgs args)
    {
        var sessionId = args.Require("session-id");
        var port = args.PositiveInt("port");
        if (port > MAX_PORT)
        {
            throw new ArgumentException("--port must be at most 65535.");
        }

        try
        {
            ClaudeUsageCollector.RunAsync(port, sessionId,
                (samples, _) => { UsageRecorder.RecordClaudeBatch(ctx, file, sessionId, samples); return Task.CompletedTask; },
                ctx.Env.Error,
                ctx.Ct,
                () => { ctx.Env.Out.WriteLine($"Claude usage collector ready on 127.0.0.1:{port}"); ctx.Env.Out.Flush(); }).GetAwaiter().GetResult();
        }
        catch (HttpListenerException ex)
        {
            throw new InvalidOperationException($"Claude usage collector could not bind loopback port {port}: {ex.Message}", ex);
        }
        return 0;
    }
}
