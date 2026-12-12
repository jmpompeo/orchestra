using System.Text.Json.Nodes;

namespace Orchestrate.Tests.Heartbeat;

// ported from tests/AgentHarness.Tests/SnapshotTests.cs: atomic reports, dashboard ownership, legacy state
public class HeartbeatReportTests
{
    const string STATE_PREFIX = "window.ORCHESTRA_HEARTBEAT = ";
    const string DEFAULT_SOURCE = "kickoff:progress.md";

    static JsonObject ValidReport() => JsonNode.Parse("""
        {"outcome":"Useful run snapshot","phase":"progressing","current":"Build report writer","next":"Verify fixtures","changes":["Established schema"],"tasks":[{"id":"T1","name":"Report writer","state":"in-progress","evidence":"Schema added; checks pending"}],"action":null,"implementation":"in-progress","validation":"pending","outcomeStatus":"unverified","outcomeEvidence":"Human behavior not observed"}
        """)!.AsObject();

    sealed class Fixture : IDisposable
    {
        readonly HeartbeatHarness _hb = new();

        public string Dir => _hb.RunDir;

        public string Dashboard => Path.Combine(Dir, "dashboard.html");

        public string StateFile => _hb.StateFile;

        public HeartbeatHarness Hb => _hb;

        public static async Task<Fixture> CreateAsync()
        {
            var fixture = new Fixture();
            var init = await fixture._hb.Hb("init", "--dir", fixture.Dir, "--run-id", "snapshot", "--total-tasks", "1", "--time-budget-minutes", "10", "--stale-after-seconds", "30");
            await Assert.That(init.ExitCode).IsEqualTo(0);
            return fixture;
        }

        public JsonObject ReadState() => JsonNode.Parse(File.ReadAllText(StateFile)[STATE_PREFIX.Length..^1])!.AsObject();

        public async Task<HeartbeatRun> Report(JsonObject value, string source = DEFAULT_SOURCE)
        {
            var input = Path.Combine(_hb.Root, "snapshot-input.json");
            File.WriteAllText(input, value.ToJsonString());
            return await _hb.Hb("report", "--dir", Dir, "--file", input, "--source", source);
        }

        public void Dispose() => _hb.Dispose();
    }

    [Test]
    public async Task Init_creates_the_bundled_local_dashboard_and_refresh_keeps_it_identical()
    {
        using var f = await Fixture.CreateAsync();
        var original = File.ReadAllText(f.Dashboard);

        var refresh = await f.Hb.Hb("dashboard", "--dir", f.Dir);

        await Assert.That(original.Contains("heartbeat.js", StringComparison.Ordinal)).IsTrue();
        await Assert.That(refresh.ExitCode).IsEqualTo(0);
        await Assert.That(refresh.Stdout).IsEqualTo(f.Dashboard + Environment.NewLine);
        await Assert.That(File.ReadAllText(f.Dashboard)).IsEqualTo(original);
    }

    [Test]
    public async Task A_modified_dashboard_is_preserved()
    {
        using var f = await Fixture.CreateAsync();
        File.AppendAllText(f.Dashboard, "user edit");

        var run = await f.Hb.Hb("dashboard", "--dir", f.Dir);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(File.ReadAllText(f.Dashboard).EndsWith("user edit", StringComparison.Ordinal)).IsTrue();
    }

    [Test]
    public async Task A_report_is_stored_with_the_writer_source_and_time()
    {
        using var f = await Fixture.CreateAsync();

        var run = await f.Report(ValidReport());
        var snapshot = f.ReadState()["snapshot"]!;

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(snapshot["source"]!.GetValue<string>()).IsEqualTo(DEFAULT_SOURCE);
        await Assert.That(snapshot["updatedAt"]!.GetValue<string>()).IsEqualTo("2026-03-01T12:00:00+00:00");
    }

    [Test]
    public async Task Events_binding_usage_and_hooks_never_refresh_the_report()
    {
        using var f = await Fixture.CreateAsync();
        await f.Report(ValidReport());
        var snapshot = f.ReadState()["snapshot"]!.DeepClone();
        f.Hb.Clock.Advance(TimeSpan.FromMinutes(5));

        await f.Hb.Hb("event", "--dir", f.Dir, "--task", "T1", "--status", "started", "--reason", "Begin checks");
        var afterEvent = JsonNode.DeepEquals(snapshot, f.ReadState()["snapshot"]);
        await f.Hb.Hb("bind", "--dir", f.Dir, "--session-id", "snapshot-session");
        var afterBind = JsonNode.DeepEquals(snapshot, f.ReadState()["snapshot"]);
        await f.Hb.Hb("usage", "--dir", f.Dir, "--source", "cursor-sdk", "--session-id", "snapshot-session", "--tokens-used", "12");
        var afterUsage = JsonNode.DeepEquals(snapshot, f.ReadState()["snapshot"]);
        await f.Hb.WithStdin("""{"session_id":"snapshot-session","hook_event_name":"PostToolUse"}""", "hook", "--dir", f.Dir);
        var afterHook = JsonNode.DeepEquals(snapshot, f.ReadState()["snapshot"]);

        await Assert.That(afterEvent).IsTrue();
        await Assert.That(afterBind).IsTrue();
        await Assert.That(afterUsage).IsTrue();
        await Assert.That(afterHook).IsTrue();
    }

    [Test]
    public async Task A_report_goes_stale_after_the_configured_seconds()
    {
        using var f = await Fixture.CreateAsync();
        await f.Report(ValidReport());

        f.Hb.Clock.Advance(TimeSpan.FromSeconds(30));
        var fresh = await f.Hb.StatusAsync();
        f.Hb.Clock.Advance(TimeSpan.FromSeconds(1));
        var stale = await f.Hb.StatusAsync();

        await Assert.That(fresh.GetProperty("reportStale").GetBoolean()).IsFalse();
        await Assert.That(stale.GetProperty("reportStale").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task A_report_that_needs_an_action_fails_and_leaves_the_snapshot_intact()
    {
        using var f = await Fixture.CreateAsync();
        var report = ValidReport();
        await f.Report(report);
        var snapshot = f.ReadState()["snapshot"]!.DeepClone();
        var invalid = (JsonObject)report.DeepClone();
        invalid["phase"] = "awaiting-input";

        var rejected = await f.Report(invalid);
        var intact = JsonNode.DeepEquals(snapshot, f.ReadState()["snapshot"]);
        invalid["action"] = JsonNode.Parse("""{"needed":"Choose scope","blocks":"Implementation"}""");
        var accepted = await f.Report(invalid);

        await Assert.That(rejected.ExitCode).IsEqualTo(2);
        await Assert.That(rejected.Stderr).Contains("Invalid snapshot fields:");
        await Assert.That(intact).IsTrue();
        await Assert.That(accepted.ExitCode).IsEqualTo(0);
    }

    [Test]
    public async Task Writer_assigned_and_unknown_fields_are_rejected()
    {
        using var f = await Fixture.CreateAsync();
        var forgedTime = ValidReport();
        forgedTime["updatedAt"] = "2026-01-01T00:00:00Z";
        var shadowedSource = ValidReport();
        shadowedSource["source"] = "invented";
        var unknown = ValidReport();
        unknown["mispelled"] = "ignored?";

        var time = await f.Report(forgedTime);
        var source = await f.Report(shadowedSource);
        var extra = await f.Report(unknown);

        await Assert.That(time.Stderr).IsEqualTo("Error: Report source and updatedAt are assigned by the writer; omit them from input." + Environment.NewLine);
        await Assert.That(source.Stderr).IsEqualTo("Error: Report source and updatedAt are assigned by the writer; omit them from input." + Environment.NewLine);
        await Assert.That(extra.Stderr).IsEqualTo("Error: Invalid snapshot JSON: The JSON property 'mispelled' could not be mapped to any .NET member contained in type 'AgentHarness.HeartbeatSnapshot'." + Environment.NewLine);
    }

    [Test]
    public async Task A_report_missing_a_field_is_rejected()
    {
        using var f = await Fixture.CreateAsync();
        var invalid = ValidReport();
        invalid.Remove("next");

        var run = await f.Report(invalid);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).StartsWith("Error: Invalid snapshot JSON: JSON deserialization for type 'AgentHarness.HeartbeatSnapshot' was missing required properties");
    }

    [Test]
    public async Task Evidence_rules_reject_hollow_reports()
    {
        using var f = await Fixture.CreateAsync();
        var achieved = ValidReport();
        achieved["outcomeStatus"] = "achieved";
        achieved["outcomeEvidence"] = "";
        var noTaskEvidence = ValidReport();
        noTaskEvidence["tasks"]![0]!["evidence"] = "";
        var duplicate = ValidReport();
        duplicate["tasks"]!.AsArray().Add(duplicate["tasks"]![0]!.DeepClone());
        var completed = ValidReport();
        completed["phase"] = "completed";

        await Assert.That((await f.Report(achieved)).ExitCode).IsEqualTo(2);
        await Assert.That((await f.Report(noTaskEvidence)).ExitCode).IsEqualTo(2);
        await Assert.That((await f.Report(duplicate)).ExitCode).IsEqualTo(2);
        await Assert.That((await f.Report(completed)).ExitCode).IsEqualTo(2);
    }

    [Test]
    public async Task Completed_implementation_and_checks_do_not_imply_an_achieved_outcome()
    {
        using var f = await Fixture.CreateAsync();
        var report = ValidReport();
        report["phase"] = "completed";
        report["implementation"] = "complete";
        report["validation"] = "passed";
        report["tasks"]![0]!["state"] = "verified";
        report["tasks"]![0]!["evidence"] = "Fixture check passed";

        var run = await f.Report(report);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(f.ReadState()["snapshot"]!["outcomeStatus"]!.GetValue<string>()).IsEqualTo("unverified");
    }

    [Test]
    public async Task Report_text_is_safely_serialized()
    {
        using var f = await Fixture.CreateAsync();
        var report = ValidReport();
        report["current"] = "</script><script>alert(1)</script>";

        var run = await f.Report(report);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(File.ReadAllText(f.StateFile).Contains("</script>", StringComparison.Ordinal)).IsFalse();
    }

    [Test]
    public async Task A_v1_run_from_before_snapshots_stays_readable_and_its_unowned_dashboard_is_preserved()
    {
        using var f = await Fixture.CreateAsync();
        var original = File.ReadAllText(f.Dashboard);
        var legacy = f.ReadState();
        legacy.Remove("snapshot");
        legacy.Remove("dashboardHash");
        File.WriteAllText(f.StateFile, STATE_PREFIX + legacy.ToJsonString() + ";");

        var status = await f.Hb.Hb("status", "--dir", f.Dir);
        var refused = await f.Hb.Hb("dashboard", "--dir", f.Dir);
        File.Delete(f.Dashboard);
        var generated = await f.Hb.Hb("dashboard", "--dir", f.Dir);

        await Assert.That(status.ExitCode).IsEqualTo(0);
        await Assert.That(refused.ExitCode).IsEqualTo(2);
        await Assert.That(generated.ExitCode).IsEqualTo(0);
        await Assert.That(File.ReadAllText(f.Dashboard)).IsEqualTo(original);
    }

    [Test]
    public async Task A_linked_dashboard_is_refused()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip.Test("creating symlinks needs elevated rights on windows");
        }

        using var f = await Fixture.CreateAsync();
        var target = Path.Combine(f.Hb.Root, "target.txt");
        File.WriteAllText(target, "target");
        File.Delete(f.Dashboard);
        File.CreateSymbolicLink(f.Dashboard, target);

        var run = await f.Hb.Hb("dashboard", "--dir", f.Dir);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(File.ReadAllText(target)).IsEqualTo("target");
    }

    [Test]
    public async Task A_directory_blocking_the_dashboard_is_refused()
    {
        using var hb = new HeartbeatHarness();
        Directory.CreateDirectory(Path.Combine(hb.RunDir, "dashboard.html"));

        var run = await hb.InitAsync();

        await Assert.That(run.Stderr).IsEqualTo("Error: A directory blocks dashboard.html." + Environment.NewLine);
    }
}
