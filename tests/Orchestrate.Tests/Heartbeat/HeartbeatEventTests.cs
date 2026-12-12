using System.Text.Json;

namespace Orchestrate.Tests.Heartbeat;

// ported from tests/AgentHarness.Tests/Program.cs: task events and what status derives from them
public class HeartbeatEventTests
{
    static Task<HeartbeatRun> Event(HeartbeatHarness hb, string task, string status, string reason, params string[] extra) =>
        hb.Hb(["event", "--dir", hb.RunDir, "--task", task, "--status", status, "--reason", reason, .. extra]);

    [Test]
    public async Task Events_compute_done_remaining_and_the_blocked_queue()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        await Assert.That((await Event(hb, "one", "started", "begin")).ExitCode).IsEqualTo(0);
        await Assert.That((await Event(hb, "one", "finished", "done")).ExitCode).IsEqualTo(0);
        await Assert.That((await Event(hb, "two", "blocked", "waiting")).ExitCode).IsEqualTo(0);
        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("done").GetInt32()).IsEqualTo(1);
        await Assert.That(summary.GetProperty("remaining").GetInt32()).IsEqualTo(2);
        await Assert.That(summary.GetProperty("blockedTasks")[0].GetString()).IsEqualTo("two");
        await Assert.That(summary.GetProperty("tokensUsed").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(summary.GetProperty("failureCounts").EnumerateObject().Count()).IsEqualTo(0);
    }

    [Test]
    public async Task First_started_event_starts_the_time_budget()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        hb.Clock.Advance(TimeSpan.FromMinutes(1));
        await Event(hb, "one", "started", "begin");
        hb.Clock.Advance(TimeSpan.FromMinutes(4));

        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("startedAt").GetString()).IsEqualTo("2026-03-01T12:01:00+00:00");
        await Assert.That(summary.GetProperty("elapsedSeconds").GetInt64()).IsEqualTo(240);
        await Assert.That(summary.GetProperty("timeOverBudget").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Time_over_budget_recommends_a_stop()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        await Event(hb, "one", "started", "begin");
        hb.Clock.Advance(TimeSpan.FromMinutes(10));

        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("timeOverBudget").GetBoolean()).IsTrue();
        await Assert.That(summary.GetProperty("stopRecommended").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task Distinct_failure_reasons_do_not_recommend_a_stop()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        await Event(hb, "four", "failed", "first");
        await Event(hb, "four", "failed", "second");
        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("failureCounts").GetProperty("four").GetInt32()).IsEqualTo(2);
        await Assert.That(summary.GetProperty("stopRecommended").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Two_matching_failures_on_one_task_recommend_a_stop()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        await Event(hb, "three", "failed", "bad");
        await Event(hb, "three", "failed", "bad");
        var summary = await hb.StatusAsync();

        await Assert.That(summary.GetProperty("failureCounts").GetProperty("three").GetInt32()).IsEqualTo(2);
        await Assert.That(summary.GetProperty("stopRecommended").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task Event_history_is_kept_in_the_state_file()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        for (var i = 0; i < 7; i++)
        {
            await Event(hb, $"t{i}", "started", "go");
        }

        var state = JsonDocument.Parse(File.ReadAllText(hb.StateFile)["window.ORCHESTRA_HEARTBEAT = ".Length..^1]).RootElement;

        await Assert.That(state.GetProperty("events").GetArrayLength()).IsEqualTo(7);
    }

    [Test]
    public async Task Invalid_status_is_rejected()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var run = await Event(hb, "one", "invalid", "bad");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: --status must be started, finished, blocked, or failed." + Environment.NewLine);
    }

    [Test]
    public async Task Task_count_cannot_decrease_but_can_grow()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var smaller = await Event(hb, "one", "started", "x", "--total-tasks", "2");
        var larger = await Event(hb, "one", "started", "x", "--total-tasks", "9");

        await Assert.That(smaller.ExitCode).IsEqualTo(2);
        await Assert.That(smaller.Stderr).IsEqualTo("Error: --total-tasks cannot decrease the task count." + Environment.NewLine);
        await Assert.That(larger.ExitCode).IsEqualTo(0);
        await Assert.That((await hb.StatusAsync()).GetProperty("totalTasks").GetInt32()).IsEqualTo(9);
    }

    [Test]
    public async Task Event_does_not_accept_guessed_token_deltas()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var run = await Event(hb, "one", "started", "x", "--tokens-used", "4");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: --tokens-used is not valid for heartbeat event." + Environment.NewLine);
    }

    [Test]
    public async Task Script_closing_text_is_escaped_in_the_state_file()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var run = await Event(hb, "safe", "blocked", "</script><script>alert(1)</script>");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(File.ReadAllText(hb.StateFile).Contains("</script>", StringComparison.Ordinal)).IsFalse();
        await Assert.That(File.ReadAllText(hb.StateFile)).Contains("\\u003C/script\\u003E");
    }

    [Test]
    [Arguments("", "started", "x", "--task requires a value.")]
    [Arguments("a\tb", "started", "x", "--task must be a nonempty ID of at most 128 characters.")]
    [Arguments("one", "started", "   ", "--reason must be nonempty and at most 4096 characters.")]
    public async Task Event_validates_its_text_fields(string task, string status, string reason, string message)
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var run = await Event(hb, task, status, reason);

        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
    }
}
