using System.Text.Json;
using Orchestrate.E2E.Harness;

namespace Orchestrate.E2E.Cli;

// the heartbeat lock is the only thing keeping parallel agents from overwriting each other's events
public class HeartbeatConcurrencyTests
{
    const int WRITERS = 20;

    [Test]
    public async Task Twenty_parallel_events_all_land_in_the_state_file()
    {
        using var sandbox = E2eSandbox.Create();
        var runDir = Path.Combine(sandbox.Root, "run");
        var init = await sandbox.RunAsync("heartbeat", "init", "--dir", runDir, "--run-id", "parallel", "--total-tasks", WRITERS.ToString(), "--time-budget-minutes", "10", "--stale-after-seconds", "30");
        await Assert.That(init.ExitCode).IsEqualTo(0);

        var runs = await Task.WhenAll(Enumerable.Range(1, WRITERS).Select(i =>
            sandbox.RunAsync("heartbeat", "event", "--dir", runDir, "--task", $"T{i}", "--status", "started", "--reason", "go")));

        foreach (var run in runs)
        {
            await Assert.That(run.ExitCode).IsEqualTo(0);
        }

        var script = await File.ReadAllTextAsync(Path.Combine(runDir, "heartbeat.js"));
        var json = script["window.ORCHESTRA_HEARTBEAT = ".Length..^1];
        using var document = JsonDocument.Parse(json);
        var tasks = document.RootElement.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("task").GetString()).ToHashSet();
        await Assert.That(tasks.Count).IsEqualTo(WRITERS);
        var status = await sandbox.RunAsync("heartbeat", "status", "--dir", runDir);
        await Assert.That(status.ExitCode).IsEqualTo(0);
    }
}
