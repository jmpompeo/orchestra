using System.Text.Json;

namespace Orchestrate.Tests.Heartbeat;

// ported from tests/AgentHarness.Tests/Program.cs: init, dashboard ownership and the first status
public class HeartbeatInitTests
{
    const string STATE_PREFIX = "window.ORCHESTRA_HEARTBEAT = ";

    [Test]
    public async Task Event_refuses_an_uninitialized_run_without_creating_files()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("event", "--dir", hb.RunDir, "--task", "one", "--status", "started", "--reason", "begin");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: Heartbeat directory does not exist." + Environment.NewLine);
        await Assert.That(Directory.Exists(hb.RunDir)).IsFalse();
    }

    [Test]
    public async Task Init_creates_the_run_with_the_exact_reusable_dashboard()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.InitAsync(extra: ["--token-budget", "100"]);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).IsEqualTo(hb.StateFile + Environment.NewLine);
        await Assert.That(File.ReadAllBytes(Path.Combine(hb.RunDir, "dashboard.html"))).IsEquivalentTo(Repo.DashboardTemplate());
        await Assert.That(File.ReadAllText(hb.StateFile).StartsWith(STATE_PREFIX + "{", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    public async Task Init_stamps_creation_time_from_the_clock()
    {
        using var hb = new HeartbeatHarness();

        await hb.InitAsync();
        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("createdAt").GetString()).IsEqualTo("2026-03-01T12:00:00+00:00");
    }

    [Test]
    public async Task Init_preserves_an_unrelated_dashboard_and_creates_no_partial_run()
    {
        using var hb = new HeartbeatHarness();
        var dir = Path.Combine(hb.Root, "dashboard-conflict");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "dashboard.html"), "user dashboard");

        var run = await hb.InitAsync(dir, "conflict");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).Contains("Preserving modified or unowned dashboard.html");
        await Assert.That(File.ReadAllText(Path.Combine(dir, "dashboard.html"))).IsEqualTo("user dashboard");
        await Assert.That(File.Exists(Path.Combine(dir, "heartbeat.js"))).IsFalse();
    }

    [Test]
    public async Task Init_refuses_a_linked_dashboard_without_a_partial_run()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip.Test("creating symlinks needs elevated rights on windows");
        }

        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        var dir = Path.Combine(hb.Root, "dashboard-linked");
        Directory.CreateDirectory(dir);
        File.CreateSymbolicLink(Path.Combine(dir, "dashboard.html"), Path.Combine(hb.RunDir, "dashboard.html"));

        var run = await hb.InitAsync(dir, "linked");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(File.Exists(Path.Combine(dir, "heartbeat.js"))).IsFalse();
    }

    [Test]
    public async Task Failed_state_write_rolls_back_only_the_generated_dashboard()
    {
        using var hb = new HeartbeatHarness();
        var dir = Path.Combine(hb.Root, "rollback");
        Directory.CreateDirectory(Path.Combine(dir, "heartbeat.js"));

        var run = await hb.InitAsync(dir, "rollback");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(File.Exists(Path.Combine(dir, "dashboard.html"))).IsFalse();
    }

    [Test]
    public async Task Init_refuses_to_overwrite_an_existing_run()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        var original = File.ReadAllText(hb.StateFile);

        var run = await hb.Hb("init", "--dir", hb.RunDir, "--run-id", "other", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: Heartbeat run already exists; refusing to overwrite it." + Environment.NewLine);
        await Assert.That(File.ReadAllText(hb.StateFile)).IsEqualTo(original);
    }

    [Test]
    public async Task Fresh_status_has_no_start_no_usage_and_no_liveness()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("createdAt").ValueKind).IsEqualTo(JsonValueKind.String);
        await Assert.That(summary.GetProperty("startedAt").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(summary.GetProperty("elapsedSeconds").GetInt64()).IsEqualTo(0);
        await Assert.That(summary.GetProperty("tokensUsed").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(summary.GetProperty("tokensOverBudget").GetBoolean()).IsFalse();
        await Assert.That(summary.GetProperty("stale").GetBoolean()).IsFalse();
        await Assert.That(summary.GetProperty("hookState").GetString()).IsEqualTo("waiting");
    }

    [Test]
    [Arguments("--total-tasks", "0", "--total-tasks must be a positive integer.")]
    [Arguments("--time-budget-minutes", "abc", "--time-budget-minutes must be a positive integer.")]
    [Arguments("--stale-after-seconds", "-4", "--stale-after-seconds must be a positive integer.")]
    [Arguments("--token-budget", "0", "--token-budget must be a positive integer.")]
    public async Task Init_rejects_a_non_positive_number(string flag, string value, string message)
    {
        using var hb = new HeartbeatHarness();
        string[] numbers = ["--total-tasks", "3", "--time-budget-minutes", "10", "--stale-after-seconds", "30"];
        var args = new List<string> { "init", "--dir", hb.RunDir, "--run-id", "r" };
        args.AddRange(numbers);
        var at = args.IndexOf(flag);
        if (at >= 0)
        {
            args[at + 1] = value;
        }
        else
        {
            args.AddRange([flag, value]);
        }

        var run = await hb.RunAsync([.. args]);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
    }

    [Test]
    public async Task Init_rejects_an_overlong_run_id()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.InitAsync(runId: new string('x', 129));

        await Assert.That(run.Stderr).IsEqualTo("Error: --run-id must be a nonempty ID of at most 128 characters." + Environment.NewLine);
    }
}
