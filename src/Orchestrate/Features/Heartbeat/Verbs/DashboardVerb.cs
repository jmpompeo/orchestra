namespace Orchestrate.Features.Heartbeat;

static class DashboardVerb
{
    public static int Run(HeartbeatContext ctx, string file)
    {
        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        DashboardFile.Check(file, state);
        DashboardFile.Write(file, state, ctx.DashboardTemplate);
        HeartbeatStore.Write(file, state, overwrite: true);
        ctx.Env.Out.WriteLine(HeartbeatPaths.DashboardFor(file));
        return 0;
    }
}
