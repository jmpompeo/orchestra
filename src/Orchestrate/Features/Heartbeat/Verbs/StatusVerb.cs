using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

static class StatusVerb
{
    public static int Run(HeartbeatContext ctx, string file)
    {
        using var guard = HeartbeatStore.Lock(file);
        var summary = SummaryBuilder.Create(HeartbeatStore.Read(file), ctx.Now);
        ctx.Env.Out.WriteLine(JsonSerializer.Serialize(summary, HeartbeatJson.Default.HeartbeatSummary));
        return 0;
    }
}
