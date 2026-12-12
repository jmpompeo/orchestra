namespace Orchestrate.Features.Heartbeat;

static class InitVerb
{
    public static int Run(HeartbeatContext ctx, string file, HeartbeatArgs args)
    {
        var runId = args.Require("run-id");
        if (!Validation.ValidRunId(runId))
        {
            throw new ArgumentException("--run-id must be a nonempty ID of at most 128 characters.");
        }

        var state = new HeartbeatState
        {
            RunId = runId,
            CreatedAt = ctx.Now,
            TotalTasks = args.PositiveInt("total-tasks"),
            TimeBudgetMinutes = args.PositiveInt("time-budget-minutes"),
            StaleAfterSeconds = args.PositiveInt("stale-after-seconds"),
            TokenBudget = args.Has("token-budget") ? args.PositiveLong("token-budget") : null,
        };
        if (!Validation.ValidState(state))
        {
            throw new ArgumentException("Invalid heartbeat run metadata.");
        }

        using var guard = HeartbeatStore.Lock(file);
        HeartbeatPaths.RefuseLinkedFile(file);
        if (File.Exists(file))
        {
            throw new InvalidOperationException("Heartbeat run already exists; refusing to overwrite it.");
        }

        DashboardFile.Check(file, state);
        DashboardFile.Write(file, state, ctx.DashboardTemplate, overwrite: false);
        try { HeartbeatStore.Write(file, state, overwrite: false); }
        catch
        {
            DashboardFile.RemoveIfOwned(file, state);
            throw;
        }
        ctx.Env.Out.WriteLine(file);
        return 0;
    }
}
