using System.Text.Json;

namespace Orchestrate.Tests.Heartbeat;

// ported from tests/AgentHarness.Tests/Program.cs: the Codex JSONL collectors
public class HeartbeatCollectCodexTests
{
    const string THREAD_STARTED = "{\"type\":\"thread.started\",\"thread_id\":\"exec-thread\"}\n";
    const string TURN_20_7 = "{\"type\":\"turn.completed\",\"usage\":{\"input_tokens\":20,\"output_tokens\":7}}\n";

    static async Task<HeartbeatHarness> Fresh()
    {
        var hb = new HeartbeatHarness();
        await hb.InitAsync();
        return hb;
    }

    static Task<HeartbeatRun> Collect(HeartbeatHarness hb, string stdin, params string[] flags) =>
        hb.WithStdin(stdin, ["collect-codex", "--dir", hb.RunDir, .. flags]);

    [Test]
    public async Task App_server_collector_keeps_only_the_bound_threads_cumulative_usage()
    {
        using var hb = await Fresh();
        await hb.Hb("bind", "--dir", hb.RunDir, "--session-id", "codex-thread");
        var stream =
            "{\"method\":\"thread/tokenUsage/updated\",\"params\":{\"threadId\":\"another-thread\",\"tokenUsage\":{\"total\":{\"totalTokens\":900}}}}\n" +
            "{\"method\":\"thread/tokenUsage/updated\",\"params\":{\"threadId\":\"codex-thread\",\"tokenUsage\":{\"total\":{\"totalTokens\":37}}}}\n" +
            "{\"method\":\"thread/tokenUsage/updated\",\"params\":{\"threadId\":\"codex-thread\",\"tokenUsage\":{\"total\":{\"totalTokens\":37}}}}\n";

        var run = await Collect(hb, stream, "--session-id", "codex-thread");
        var summary = await hb.StatusAsync();

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(summary.GetProperty("tokensUsed").GetInt64()).IsEqualTo(37);
        await Assert.That(summary.GetProperty("usageSource").GetString()).IsEqualTo("codex-app-server");
    }

    [Test]
    public async Task Exec_collector_rejects_an_empty_stream()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, "", "--stream-id", "empty-invocation");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: Codex exec stream ended before a completed turn with usage." + Environment.NewLine);
    }

    [Test]
    public async Task Exec_collector_rejects_eof_before_a_turn_completes_and_invents_no_usage()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, "{\"type\":\"thread.started\",\"thread_id\":\"truncated-thread\"}\n{\"type\":\"turn.started\"}\n", "--stream-id", "truncated-invocation");
        var summary = await hb.StatusAsync();

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(summary.GetProperty("tokensUsed").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task Exec_collector_rejects_a_failed_terminal_turn()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, "{\"type\":\"thread.started\",\"thread_id\":\"truncated-thread\"}\n{\"type\":\"turn.failed\"}\n", "--stream-id", "failed-invocation");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: Codex exec turn failed." + Environment.NewLine);
    }

    [Test]
    public async Task Exec_collector_rejects_eof_during_a_later_turn()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, "{\"type\":\"thread.started\",\"thread_id\":\"truncated-thread\"}\n" + TURN_20_7 + "{\"type\":\"turn.started\"}\n", "--stream-id", "partial-second-turn");

        await Assert.That(run.ExitCode).IsEqualTo(2);
    }

    [Test]
    public async Task Exec_usage_needs_a_thread_started_identity()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, TURN_20_7, "--session-id", "exec-thread");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: Codex usage arrived before thread.started." + Environment.NewLine);
    }

    [Test]
    public async Task Exec_collector_binds_the_thread_and_does_not_double_count_cached_input()
    {
        using var hb = await Fresh();
        var stream = THREAD_STARTED + "{\"type\":\"turn.completed\",\"usage\":{\"input_tokens\":20,\"cached_input_tokens\":5,\"output_tokens\":7}}\n";

        var run = await Collect(hb, stream, "--stream-id", "invocation-one");
        var summary = await hb.StatusAsync();

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(summary.GetProperty("boundSessionId").GetString()).IsEqualTo("exec-thread");
        await Assert.That(summary.GetProperty("tokensUsed").GetInt64()).IsEqualTo(27);
        await Assert.That(summary.GetProperty("usageSource").GetString()).IsEqualTo("codex-exec");
    }

    [Test]
    public async Task Exec_replay_is_deduplicated_and_a_resumed_invocation_counts()
    {
        using var hb = await Fresh();
        var stream = THREAD_STARTED + TURN_20_7;
        await Collect(hb, stream, "--stream-id", "invocation-one");

        var replay = await Collect(hb, stream, "--stream-id", "invocation-one");
        var resumed = await Collect(hb, stream, "--stream-id", "invocation-two");
        var summary = await hb.StatusAsync();

        await Assert.That(replay.ExitCode).IsEqualTo(0);
        await Assert.That(resumed.ExitCode).IsEqualTo(0);
        await Assert.That(summary.GetProperty("tokensUsed").GetInt64()).IsEqualTo(54);
    }

    [Test]
    public async Task A_stream_for_another_session_is_refused()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, THREAD_STARTED, "--session-id", "different");

        await Assert.That(run.Stderr).IsEqualTo("Error: Codex stream belongs to a different session." + Environment.NewLine);
    }

    [Test]
    public async Task A_line_that_is_not_json_is_refused()
    {
        using var hb = await Fresh();

        var run = await Collect(hb, "not json\n");

        await Assert.That(run.Stderr).IsEqualTo("Error: Codex stream contains invalid JSON." + Environment.NewLine);
    }
}
