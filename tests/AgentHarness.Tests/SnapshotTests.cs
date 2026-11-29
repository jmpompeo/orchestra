using AgentHarness;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class SnapshotTests
{
    internal static void Run(HarnessApp app, string root)
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception("FAILED snapshot: " + message);
        }
        int Run(params string[] args)
        {
            var output = Console.Out; var error = Console.Error;
            using var sink = new StringWriter();
            try { Console.SetOut(sink); Console.SetError(sink); return app.Run(new[] { "heartbeat" }.Concat(args).ToArray()); }
            finally { Console.SetOut(output); Console.SetError(error); }
        }
        var directory = Path.Combine(root, "snapshot-run");
        Check(Run("init", "--dir", directory, "--run-id", "snapshot", "--total-tasks", "1", "--time-budget-minutes", "10", "--stale-after-seconds", "30") == 0, "init");
        var dashboard = Path.Combine(directory, "dashboard.html");
        var original = File.ReadAllText(dashboard);
        Check(original.Contains("heartbeat.js", StringComparison.Ordinal), "init creates bundled local dashboard");
        Check(Run("dashboard", "--dir", directory) == 0 && File.ReadAllText(dashboard) == original, "owned dashboard refresh parity");
        File.AppendAllText(dashboard, "user edit");
        Check(Run("dashboard", "--dir", directory) == 2 && File.ReadAllText(dashboard).EndsWith("user edit", StringComparison.Ordinal), "preserve modified dashboard");
        File.WriteAllText(dashboard, original);
        var stateFile = Path.Combine(directory, "heartbeat.js");
        JsonObject ReadState() => JsonNode.Parse(File.ReadAllText(stateFile)["window.ORCHESTRA_HEARTBEAT = ".Length..^1])!.AsObject();
        var input = Path.Combine(root, "snapshot-input.json");
        var report = JsonNode.Parse("""
            {"outcome":"Useful run snapshot","phase":"progressing","current":"Build report writer","next":"Verify fixtures","changes":["Established schema"],"tasks":[{"id":"T1","name":"Report writer","state":"in-progress","evidence":"Schema added; checks pending"}],"action":null,"implementation":"in-progress","validation":"pending","outcomeStatus":"unverified","outcomeEvidence":"Human behavior not observed"}
            """)!.AsObject();
        int Report(JsonObject value)
        {
            File.WriteAllText(input, value.ToJsonString());
            return Run("report", "--dir", directory, "--file", input, "--source", "kickoff:progress.md");
        }
        Check(Report(report) == 0, "atomic report accepted");
        var snapshot = ReadState()["snapshot"]!.DeepClone();
        Check(snapshot["source"]!.GetValue<string>() == "kickoff:progress.md" && snapshot["updatedAt"] is not null, "explicit source and writer time");
        Check(Run("event", "--dir", directory, "--task", "T1", "--status", "started", "--reason", "Begin checks") == 0 && JsonNode.DeepEquals(snapshot, ReadState()["snapshot"]), "event does not refresh substantive evidence");
        Check(Run("bind", "--dir", directory, "--session-id", "snapshot-session") == 0 && JsonNode.DeepEquals(snapshot, ReadState()["snapshot"]), "binding does not refresh report");
        Check(Run("usage", "--dir", directory, "--source", "cursor-sdk", "--session-id", "snapshot-session", "--tokens-used", "12") == 0 && JsonNode.DeepEquals(snapshot, ReadState()["snapshot"]), "usage does not refresh report");
        var priorInput = Console.In;
        try
        {
            Console.SetIn(new StringReader("""{"session_id":"snapshot-session","hook_event_name":"PostToolUse"}"""));
            Check(Run("hook", "--dir", directory) == 0 && JsonNode.DeepEquals(snapshot, ReadState()["snapshot"]), "hook does not refresh report");
        }
        finally { Console.SetIn(priorInput); }
        var invalid = (JsonObject)report.DeepClone(); invalid["phase"] = "awaiting-input";
        Check(Report(invalid) == 2 && JsonNode.DeepEquals(snapshot, ReadState()["snapshot"]), "action required and failed report leaves snapshot intact");
        invalid["action"] = JsonNode.Parse("""{"needed":"Choose scope","blocks":"Implementation"}""");
        Check(Report(invalid) == 0, "explicit action accepted");
        invalid = (JsonObject)report.DeepClone(); invalid.Remove("next");
        Check(Report(invalid) == 2, "missing field rejected");
        invalid = (JsonObject)report.DeepClone(); invalid["updatedAt"] = "2026-01-01T00:00:00Z";
        Check(Report(invalid) == 2, "caller cannot forge report time");
        invalid = (JsonObject)report.DeepClone(); invalid["source"] = "invented";
        Check(Report(invalid) == 2, "caller cannot shadow source");
        invalid = (JsonObject)report.DeepClone(); invalid["mispelled"] = "ignored?";
        Check(Report(invalid) == 2, "unknown field rejected");
        invalid = (JsonObject)report.DeepClone(); invalid["outcomeStatus"] = "achieved"; invalid["outcomeEvidence"] = "";
        Check(Report(invalid) == 2, "achieved outcome needs evidence");
        invalid = (JsonObject)report.DeepClone(); invalid["tasks"]![0]!["evidence"] = "";
        Check(Report(invalid) == 2, "task progress needs evidence");
        invalid = (JsonObject)report.DeepClone(); invalid["tasks"]!.AsArray().Add(invalid["tasks"]![0]!.DeepClone());
        Check(Report(invalid) == 2, "duplicate task IDs rejected");
        invalid = (JsonObject)report.DeepClone(); invalid["phase"] = "completed";
        Check(Report(invalid) == 2, "completion cannot imply pending verification passed");
        invalid["implementation"] = "complete"; invalid["validation"] = "passed"; invalid["tasks"]![0]!["state"] = "verified";
        invalid["tasks"]![0]!["evidence"] = "Fixture check passed";
        Check(Report(invalid) == 0 && ReadState()["snapshot"]!["outcomeStatus"]!.GetValue<string>() == "unverified", "completed implementation and checks do not imply achieved user outcome");
        report["current"] = "</script><script>alert(1)</script>";
        Check(Report(report) == 0 && !File.ReadAllText(stateFile).Contains("</script>", StringComparison.Ordinal), "report text safely serialized");
        // Simulate a v1 run from before snapshots and dashboard ownership existed.
        var legacy = ReadState(); legacy.Remove("snapshot"); legacy.Remove("dashboardHash");
        File.WriteAllText(stateFile, "window.ORCHESTRA_HEARTBEAT = " + legacy.ToJsonString() + ";");
        Check(Run("status", "--dir", directory) == 0, "legacy state readable");
        Check(Run("dashboard", "--dir", directory) == 2 && File.ReadAllText(dashboard) == original, "legacy unowned dashboard preserved");
        File.Delete(dashboard);
        Check(Run("dashboard", "--dir", directory) == 0 && File.ReadAllText(dashboard) == original, "legacy opt-in canonical generation after explicit move");
        var conflict = Path.Combine(root, "dashboard-conflict"); Directory.CreateDirectory(conflict);
        File.WriteAllText(Path.Combine(conflict, "dashboard.html"), "user file");
        Check(Run("init", "--dir", conflict, "--run-id", "conflict", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1") == 2 && !File.Exists(Path.Combine(conflict, "heartbeat.js")), "init preserves pre-existing dashboard without half initializing run");
        var rollback = Path.Combine(root, "snapshot-init-rollback");
        Directory.CreateDirectory(Path.Combine(rollback, "heartbeat.js"));
        Check(Run("init", "--dir", rollback, "--run-id", "rollback", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1") == 2 && !File.Exists(Path.Combine(rollback, "dashboard.html")), "failed heartbeat initialization rolls back only its generated dashboard");
        if (!OperatingSystem.IsWindows())
        {
            File.Delete(dashboard); File.CreateSymbolicLink(dashboard, input);
            Check(Run("dashboard", "--dir", directory) == 2 && File.ReadAllText(input).Contains("Useful run snapshot", StringComparison.Ordinal), "linked dashboard refused");
            File.Delete(dashboard);
        }
    }
}
