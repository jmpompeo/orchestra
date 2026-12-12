namespace Orchestrate.Features.Heartbeat;

// legacy order: the run directory first, then init, then the "not initialized" check, then the verb
static class HeartbeatRunner
{
    public static int Run(HeartbeatContext ctx, string verb, HeartbeatArgs args)
    {
        var directory = args.Require("dir");
        var file = HeartbeatPaths.FileFor(directory, createDirectory: verb == "init");
        if (verb == "init")
        {
            return InitVerb.Run(ctx, file, args);
        }

        if (!File.Exists(file))
        {
            throw new InvalidOperationException("Heartbeat run has not been initialized.");
        }

        return verb switch
        {
            "status" => StatusVerb.Run(ctx, file),
            "bind" => BindVerb.Run(file, args),
            "event" => EventVerb.Run(ctx, file, args),
            "report" => ReportVerb.Run(ctx, file, args),
            "dashboard" => DashboardVerb.Run(ctx, file),
            "usage" => UsageVerb.Run(ctx, file, args),
            "collect-codex" => CollectCodexVerb.Run(ctx, file, args),
            "collect-claude" => CollectClaudeVerb.Run(ctx, file, args),
            _ => HookVerb.Run(ctx, file),
        };
    }
}
