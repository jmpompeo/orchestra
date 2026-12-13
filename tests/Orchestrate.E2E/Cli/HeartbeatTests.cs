using Orchestrate.E2E.Harness;

namespace Orchestrate.E2E.Cli;

// the dashboard template is embedded in the native exe, so this is the proof it loads outside the test process
public class HeartbeatTests
{
    [Test]
    public async Task A_run_goes_from_init_to_a_dashboard_through_the_native_exe()
    {
        using var sandbox = E2eSandbox.Create();
        var runDir = Path.Combine(sandbox.Root, "run");
        var template = await File.ReadAllBytesAsync(Path.Combine(RepoRoot(), "skills", "prep", "templates", "dashboard.html"));

        var init = await sandbox.RunAsync("heartbeat", "init", "--dir", runDir, "--run-id", "e2e-run", "--total-tasks", "2", "--time-budget-minutes", "10", "--stale-after-seconds", "30");
        var dashboardAfterInit = await File.ReadAllBytesAsync(Path.Combine(runDir, "dashboard.html"));
        File.Delete(Path.Combine(runDir, "dashboard.html"));
        var eventRun = await sandbox.RunAsync("heartbeat", "event", "--dir", runDir, "--task", "T1", "--status", "started", "--reason", "go");
        var status = await sandbox.RunAsync("heartbeat", "status", "--dir", runDir);
        var dashboard = await sandbox.RunAsync("heartbeat", "dashboard", "--dir", runDir);

        await Assert.That(init.ExitCode).IsEqualTo(0);
        await Assert.That(init.Stderr).IsEmpty();
        await Assert.That(init.Stdout.Trim()).IsEqualTo(Path.Combine(runDir, "heartbeat.js"));
        await Assert.That(dashboardAfterInit).IsEquivalentTo(template);
        await Assert.That(eventRun.ExitCode).IsEqualTo(0);
        await Assert.That(status.ExitCode).IsEqualTo(0);
        await Assert.That(status.Stdout).Contains("\"runId\":\"e2e-run\"");
        await Assert.That(dashboard.ExitCode).IsEqualTo(0);
        await Assert.That(dashboard.Stderr).IsEmpty();
        await Assert.That(await File.ReadAllBytesAsync(Path.Combine(runDir, "dashboard.html"))).IsEquivalentTo(template);
    }

    [Test]
    public async Task A_malformed_call_prints_the_legacy_error_and_exits_two()
    {
        using var sandbox = E2eSandbox.Create();

        var run = await sandbox.RunAsync("heartbeat", "init", "--dir", Path.Combine(sandbox.Root, "run"), "--run-id");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stdout).IsEmpty();
        await Assert.That(run.Stderr).IsEqualTo($"Error: --run-id requires a value.{Environment.NewLine}");
    }

    static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Orchestrate.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("cannot find Orchestrate.slnx above " + AppContext.BaseDirectory);
    }
}
