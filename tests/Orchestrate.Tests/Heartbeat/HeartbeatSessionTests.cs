using System.Text.Json;

namespace Orchestrate.Tests.Heartbeat;

// ported from tests/AgentHarness.Tests/Program.cs: hook liveness, session binding and absolute usage
public class HeartbeatSessionTests
{
    static string Hook(string name, string session, string extra = "") =>
        JsonSerializer.Serialize(new Dictionary<string, string> { ["hook_event_name"] = name, ["session_id"] = session }) + extra;

    static Task<HeartbeatRun> Bind(HeartbeatHarness hb, string session, params string[] extra) =>
        hb.Hb(["bind", "--dir", hb.RunDir, "--session-id", session, .. extra]);

    static Task<HeartbeatRun> Usage(HeartbeatHarness hb, string source, string session, string tokens) =>
        hb.Hb("usage", "--dir", hb.RunDir, "--source", source, "--session-id", session, "--tokens-used", tokens);

    static async Task<HeartbeatHarness> Started(params string[] initExtra)
    {
        var hb = new HeartbeatHarness();
        await hb.InitAsync(extra: initExtra);
        return hb;
    }

    [Test]
    public async Task Large_native_hook_payload_records_only_probe_fields()
    {
        using var hb = await Started();
        var payload = JsonSerializer.Serialize(new { hook_event_name = "PostToolUse", session_id = "preflight", tool_response = new string('x', 1_100_000), tool_input = "secret" });

        var run = await hb.WithStdin(payload, "hook", "--dir", hb.RunDir);
        var summary = await hb.StatusAsync();

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(summary.GetProperty("lastProbeSessionId").GetString()).IsEqualTo("preflight");
        await Assert.That(summary.GetProperty("lastProbeAt").ValueKind).IsEqualTo(JsonValueKind.String);
        await Assert.That(summary.GetProperty("lastHookAt").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(summary.GetProperty("hookState").GetString()).IsEqualTo("waiting");
        var script = File.ReadAllText(hb.StateFile);
        await Assert.That(script.Length < 100_000).IsTrue();
        await Assert.That(script.Contains("secret", StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    [Arguments("{\"hook_event_name\":\"PostToolUse\"}", "Hook input requires a valid session_id.")]
    [Arguments("{\"hook_event_name\":\"PostToolUse\",\"session_id\":\"\"}", "Hook input requires a valid session_id.")]
    [Arguments("{\"hook_event_name\":\"Unknown\",\"session_id\":\"preflight\"}", "Hook event must be PostToolUse or Stop.")]
    [Arguments("not json", "Hook input must be valid JSON.")]
    [Arguments("[1]", "Hook input must be a JSON object.")]
    public async Task Hook_rejects_bad_payloads(string payload, string message)
    {
        using var hb = await Started();

        var run = await hb.WithStdin(payload, "hook", "--dir", hb.RunDir);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
    }

    [Test]
    public async Task Hook_accepts_the_alternate_event_field_names()
    {
        using var hb = await Started();
        await Bind(hb, "kickoff");

        var run = await hb.WithStdin("{\"hookEventName\":\"Stop\",\"session_id\":\"kickoff\"}", "hook", "--dir", hb.RunDir);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That((await hb.StatusAsync()).GetProperty("hookState").GetString()).IsEqualTo("stopped");
    }

    [Test]
    public async Task Binding_resets_liveness_to_waiting()
    {
        using var hb = await Started();

        var run = await Bind(hb, "kickoff");
        var summary = await hb.StatusAsync();

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(summary.GetProperty("boundSessionId").GetString()).IsEqualTo("kickoff");
        await Assert.That(summary.GetProperty("lastHookAt").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(summary.GetProperty("hookState").GetString()).IsEqualTo("waiting");
    }

    [Test]
    public async Task Only_the_bound_session_moves_liveness()
    {
        using var hb = await Started();
        await Bind(hb, "kickoff");

        await hb.WithStdin(Hook("PostToolUse", "other"), "hook", "--dir", hb.RunDir);
        var unrelated = await hb.StatusAsync();
        await hb.WithStdin(Hook("PostToolUse", "kickoff"), "hook", "--dir", hb.RunDir);
        await hb.WithStdin(Hook("Stop", "other"), "hook", "--dir", hb.RunDir);
        var active = await hb.StatusAsync();
        await hb.WithStdin(Hook("Stop", "kickoff"), "hook", "--dir", hb.RunDir);
        var stopped = await hb.StatusAsync();

        await Assert.That(unrelated.GetProperty("lastHookAt").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(unrelated.GetProperty("hookState").GetString()).IsEqualTo("waiting");
        await Assert.That(active.GetProperty("hookState").GetString()).IsEqualTo("active");
        await Assert.That(active.GetProperty("lastHookAt").ValueKind).IsEqualTo(JsonValueKind.String);
        await Assert.That(stopped.GetProperty("hookState").GetString()).IsEqualTo("stopped");
    }

    [Test]
    public async Task An_active_run_goes_stale_after_the_configured_seconds()
    {
        using var hb = await Started();
        await Bind(hb, "kickoff");
        await hb.WithStdin(Hook("PostToolUse", "kickoff"), "hook", "--dir", hb.RunDir);

        hb.Clock.Advance(TimeSpan.FromSeconds(30));
        var fresh = await hb.StatusAsync();
        hb.Clock.Advance(TimeSpan.FromSeconds(1));
        var stale = await hb.StatusAsync();

        await Assert.That(fresh.GetProperty("stale").GetBoolean()).IsFalse();
        await Assert.That(stale.GetProperty("stale").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task Bind_refuses_a_different_session_unless_replaced_with_the_expected_one()
    {
        using var hb = await Started();
        await Bind(hb, "kickoff");

        var refused = await Bind(hb, "other");
        var wrongExpected = await Bind(hb, "resume", "--replace", "--expected-session-id", "other");
        var swapped = await Bind(hb, "resume", "--replace", "--expected-session-id", "kickoff");
        var needsReplace = await Bind(hb, "x", "--expected-session-id", "resume");

        await Assert.That(refused.Stderr).IsEqualTo("Error: Heartbeat run is already bound to a different session." + Environment.NewLine);
        await Assert.That(wrongExpected.Stderr).IsEqualTo("Error: Heartbeat binding changed since the previous session check." + Environment.NewLine);
        await Assert.That(swapped.ExitCode).IsEqualTo(0);
        await Assert.That(needsReplace.Stderr).IsEqualTo("Error: --expected-session-id requires --replace and a valid ID." + Environment.NewLine);
        await Assert.That((await hb.StatusAsync()).GetProperty("boundSessionId").GetString()).IsEqualTo("resume");
    }

    [Test]
    public async Task Usage_is_absolute_idempotent_and_never_lowered()
    {
        using var hb = await Started("--token-budget", "100");
        await Bind(hb, "kickoff");

        var other = await Usage(hb, "cursor-sdk", "other", "9");
        var first = await Usage(hb, "cursor-sdk", "kickoff", "14");
        var repeat = await Usage(hb, "cursor-sdk", "kickoff", "14");
        var lower = await Usage(hb, "cursor-sdk", "kickoff", "7");
        var mixed = await Usage(hb, "claude-otel", "kickoff", "7");
        var summary = await hb.StatusAsync();

        await Assert.That(other.Stderr).IsEqualTo("Error: Usage session does not match the bound run session." + Environment.NewLine);
        await Assert.That(first.ExitCode).IsEqualTo(0);
        await Assert.That(repeat.ExitCode).IsEqualTo(0);
        await Assert.That(lower.ExitCode).IsEqualTo(0);
        await Assert.That(mixed.Stderr).IsEqualTo("Error: Run usage is already measured by a different source." + Environment.NewLine);
        await Assert.That(summary.GetProperty("tokensUsed").GetInt64()).IsEqualTo(14);
        await Assert.That(summary.GetProperty("usageSource").GetString()).IsEqualTo("cursor-sdk");
        await Assert.That(summary.GetProperty("usageUpdatedAt").GetString()).IsEqualTo("2026-03-01T12:00:00+00:00");
    }

    [Test]
    public async Task Resumed_sessions_aggregate_and_a_budget_crossing_is_flagged()
    {
        using var hb = await Started("--token-budget", "100");
        await Bind(hb, "kickoff");
        await Usage(hb, "cursor-sdk", "kickoff", "14");
        await Bind(hb, "resume", "--replace", "--expected-session-id", "kickoff");
        var rebound = await hb.StatusAsync();

        await Usage(hb, "cursor-sdk", "resume", "10");
        var summed = await hb.StatusAsync();
        await Usage(hb, "cursor-sdk", "resume", "100");
        var over = await hb.StatusAsync();

        await Assert.That(rebound.GetProperty("tokensUsed").GetInt64()).IsEqualTo(14);
        await Assert.That(summed.GetProperty("tokensUsed").GetInt64()).IsEqualTo(24);
        await Assert.That(summed.GetProperty("tokensOverBudget").GetBoolean()).IsFalse();
        await Assert.That(over.GetProperty("tokensUsed").GetInt64()).IsEqualTo(114);
        await Assert.That(over.GetProperty("tokensOverBudget").GetBoolean()).IsTrue();
        await Assert.That(over.GetProperty("stopRecommended").GetBoolean()).IsTrue();
    }

    [Test]
    [Arguments("nope", "kickoff", "7", "Unknown usage source.")]
    [Arguments("cursor-sdk", "kickoff", "-1", "--tokens-used must be a nonnegative integer.")]
    [Arguments("cursor-sdk", "kickoff", "x", "--tokens-used must be a nonnegative integer.")]
    public async Task Usage_rejects_bad_values(string source, string session, string tokens, string message)
    {
        using var hb = await Started();
        await Bind(hb, "kickoff");

        var run = await Usage(hb, source, session, tokens);

        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
    }
}
