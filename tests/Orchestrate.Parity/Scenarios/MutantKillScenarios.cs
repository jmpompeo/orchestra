using System.Text.Json.Nodes;

namespace Orchestrate.Parity;

// cases added after mutation checking found nothing red: zero totals and the legacy wording of json type errors
public static class MutantKillScenarios
{
    static string[] Report() => Hb.Cmd("report", "--file", "{project}/snap.json", "--source", "kickoff:progress.md");

    static ScenarioBuilder BadSnapshot(string id, Action<JsonObject> edit)
    {
        return Hb.Initialized(id).Do("write the snapshot input", sb => sb.Write("project/snap.json", Hb.Snapshot(edit))).Run(Report());
    }

    public static IEnumerable<Scenario> Get()
    {
        yield return Hb.Bound("heartbeat/codex-app-server-zero-total-recorded")
            .RunIn("""{"method":"thread/tokenUsage/updated","params":{"threadId":"sess-1","tokenUsage":{"total":{"totalTokens":0}}}}""" + "\n", Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));

        // the type error names the string property it could not read, one scenario per property the message rewrite lists
        yield return BadSnapshot("heartbeat/report-type-error-task-evidence", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":"pending","evidence":5}]"""));
        yield return BadSnapshot("heartbeat/report-type-error-task-id", o => o["tasks"] = JsonNode.Parse("""[{"id":5,"name":"a","state":"pending","evidence":""}]"""));
        yield return BadSnapshot("heartbeat/report-type-error-task-name", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":5,"state":"pending","evidence":""}]"""));
        yield return BadSnapshot("heartbeat/report-type-error-task-state", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":5,"evidence":""}]"""));
        yield return BadSnapshot("heartbeat/report-type-error-action-needed", o => o["action"] = new JsonObject { ["needed"] = 5, ["blocks"] = "x" });
        yield return BadSnapshot("heartbeat/report-type-error-action-blocks", o => o["action"] = new JsonObject { ["needed"] = "x", ["blocks"] = 5 });
        yield return BadSnapshot("heartbeat/report-type-error-outcome-evidence", o => o["outcomeEvidence"] = 5);
        yield return BadSnapshot("heartbeat/report-type-error-phase", o => o["phase"] = 5);
        yield return BadSnapshot("heartbeat/report-type-error-implementation", o => o["implementation"] = 5);
    }
}
