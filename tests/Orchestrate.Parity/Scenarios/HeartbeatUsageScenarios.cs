using System.Text.Json.Nodes;

namespace Orchestrate.Parity;

// report snapshots, absolute usage, and the codex jsonl collector
public static class HeartbeatUsageScenarios
{
    static string[] Report(string source = "kickoff:progress.md") => Hb.Cmd("report", "--file", "{project}/snap.json", "--source", source);

    static ScenarioBuilder WithSnapshot(string id, string json)
    {
        return Hb.Initialized(id).Do("write the snapshot input", sb => sb.Write("project/snap.json", json)).Run(Report());
    }

    static string Line(string type, string payload = "") => "{\"type\":\"" + type + "\"" + payload + "}";

    const string APP_SERVER = """{"method":"thread/tokenUsage/updated","params":{"threadId":"THREAD","tokenUsage":{"total":{"totalTokens":TOKENS}}}}""";

    static string AppServer(string thread, long tokens) => APP_SERVER.Replace("THREAD", thread, StringComparison.Ordinal).Replace("TOKENS", tokens.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);

    static string Jsonl(params string[] lines) => string.Join('\n', lines) + "\n";

    public static IEnumerable<Scenario> Get()
    {
        // report
        yield return WithSnapshot("heartbeat/report-valid", Hb.Snapshot()).Run(Hb.Cmd("status"));
        yield return WithSnapshot("heartbeat/report-replaces-previous", Hb.Snapshot())
            .Do("write a second snapshot", sb => sb.Write("project/snap.json", Hb.Snapshot(o => o["current"] = "Second")))
            .Run(Report("second:source"))
            .Run(Hb.Cmd("status"));
        yield return WithSnapshot("heartbeat/report-event-bind-usage-hook-keep-snapshot", Hb.Snapshot())
            .Run(Hb.Event("T1", "started", "go"))
            .Run(Hb.Bind("s1"))
            .Run(Hb.Usage("cursor-sdk", "s1", "5"));
        yield return WithSnapshot("heartbeat/report-awaiting-input-with-action", Hb.Snapshot(o =>
        {
            o["phase"] = "awaiting-input";
            o["action"] = new JsonObject { ["needed"] = "Choose scope", ["blocks"] = "Implementation" };
        }));
        yield return WithSnapshot("heartbeat/report-completed", Hb.Snapshot(o =>
        {
            o["phase"] = "completed";
            o["implementation"] = "complete";
            o["validation"] = "passed";
            o["outcomeStatus"] = "achieved";
            o["outcomeEvidence"] = "Checked by hand";
            o["tasks"] = JsonNode.Parse("""[{"id":"T1","name":"Writer","state":"verified","evidence":"tests pass"}]""");
        }));
        yield return WithSnapshot("heartbeat/report-resumed-phase", Hb.Snapshot(o => o["phase"] = "resumed"));
        yield return WithSnapshot("heartbeat/report-completed-with-validation-pending", Hb.Snapshot(o =>
        {
            o["phase"] = "completed";
            o["implementation"] = "complete";
            o["validation"] = "pending";
            o["tasks"] = JsonNode.Parse("""[{"id":"T1","name":"Writer","state":"verified","evidence":"tests pass"}]""");
        }));
        yield return WithSnapshot("heartbeat/report-pending-task-may-have-empty-evidence", Hb.Snapshot(o => o["tasks"] = JsonNode.Parse("""[{"id":"T1","name":"Writer","state":"pending","evidence":""}]""")));
        yield return ScenarioBuilder.New("heartbeat/report-missing-source").Run(Hb.Init()).Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot())).Run(Hb.Cmd("report", "--file", "{project}/snap.json"));
        yield return ScenarioBuilder.New("heartbeat/report-missing-file-option").Run(Hb.Init()).Run(Hb.Cmd("report", "--source", "s"));
        yield return ScenarioBuilder.New("heartbeat/report-input-file-missing").Run(Hb.Init()).Run(Report());
        yield return ScenarioBuilder.New("heartbeat/report-source-too-long").Run(Hb.Init()).Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot())).Run(Report(new string('s', 257)));
        yield return ScenarioBuilder.New("heartbeat/report-source-256-ok").Run(Hb.Init()).Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot())).Run(Report(new string('s', 256)));
        yield return ScenarioBuilder.New("heartbeat/report-source-control-character").Run(Hb.Init()).Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot())).Run(Report("a\tb"));
        yield return ScenarioBuilder.New("heartbeat/report-source-blank").Run(Hb.Init()).Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot())).Run(Report("   "));
        yield return ScenarioBuilder.New("heartbeat/report-input-over-1mb")
            .Run(Hb.Init())
            .Do("input", sb => sb.Write("project/snap.json", new string(' ', 1_000_001)))
            .Run(Report());
        yield return ScenarioBuilder.New("heartbeat/report-input-exactly-1mb-is-parsed")
            .Run(Hb.Init())
            .Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot() + new string(' ', 1_000_000 - Hb.Snapshot().Length)))
            .Run(Report());
        yield return WithSnapshot("heartbeat/report-not-json", "{").Run(Hb.Cmd("status"));
        yield return WithSnapshot("heartbeat/report-empty-input", "");
        yield return WithSnapshot("heartbeat/report-json-array", "[]");
        yield return WithSnapshot("heartbeat/report-json-null", "null");
        yield return WithSnapshot("heartbeat/report-contains-updatedAt", Hb.Snapshot(o => o["updatedAt"] = "2026-01-01T00:00:00Z"));
        yield return WithSnapshot("heartbeat/report-contains-source", Hb.Snapshot(o => o["source"] = "me"));
        yield return WithSnapshot("heartbeat/report-unknown-member", Hb.Snapshot(o => o["surprise"] = 1));
        yield return WithSnapshot("heartbeat/report-member-case-mismatch", Hb.Snapshot(o =>
        {
            o.Remove("outcome");
            o["Outcome"] = "Capitalized";
        }));
        foreach (var field in new[] { "outcome", "phase", "current", "next", "changes", "tasks", "action", "implementation", "validation", "outcomeStatus", "outcomeEvidence" })
        {
            yield return WithSnapshot("heartbeat/report-missing-" + field, Hb.Snapshot(o => o.Remove(field)));
        }
        foreach (var (name, edit) in new (string, Action<JsonObject>)[]
        {
            ("blank-outcome", o => o["outcome"] = "  "),
            ("outcome-too-long", o => o["outcome"] = new string('x', 4097)),
            ("unknown-phase", o => o["phase"] = "dreaming"),
            ("blocked-without-action", o => o["phase"] = "blocked"),
            ("awaiting-input-without-action", o => o["phase"] = "awaiting-input"),
            ("action-blank-needed", o => o["action"] = new JsonObject { ["needed"] = "", ["blocks"] = "x" }),
            ("action-blank-blocks", o => o["action"] = new JsonObject { ["needed"] = "x", ["blocks"] = "" }),
            ("too-many-changes", o => o["changes"] = new JsonArray(Enumerable.Range(0, 31).Select(i => (JsonNode?)JsonValue.Create("c" + i)).ToArray())),
            ("thirty-changes-ok", o => o["changes"] = new JsonArray(Enumerable.Range(0, 30).Select(i => (JsonNode?)JsonValue.Create("c" + i)).ToArray())),
            ("blank-change", o => o["changes"] = new JsonArray("ok", " ")),
            ("empty-changes-ok", o => o["changes"] = new JsonArray()),
            ("empty-tasks", o => o["tasks"] = new JsonArray()),
            ("duplicate-task-ids", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":"in-progress","evidence":"e"},{"id":"T","name":"b","state":"in-progress","evidence":"e"}]""")),
            ("task-bad-state", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":"done","evidence":"e"}]""")),
            ("task-blank-name", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":" ","state":"in-progress","evidence":"e"}]""")),
            ("task-name-257", o => o["tasks"] = JsonNode.Parse("{\"tasks\":[{\"id\":\"T\",\"name\":\"" + new string('n', 257) + "\",\"state\":\"in-progress\",\"evidence\":\"e\"}]}")!["tasks"]!.DeepClone()),
            ("task-evidence-required-unless-pending", o => o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":"verified","evidence":""}]""")),
            ("task-bad-id", o => o["tasks"] = JsonNode.Parse("""[{"id":"a\tb","name":"a","state":"pending","evidence":""}]""")),
            ("task-null-element", o => o["tasks"] = JsonNode.Parse("[null]")),
            ("tasks-201", o => o["tasks"] = new JsonArray(Enumerable.Range(0, 201).Select(i => (JsonNode?)JsonNode.Parse("{\"id\":\"T" + i + "\",\"name\":\"n\",\"state\":\"pending\",\"evidence\":\"\"}")).ToArray())),
            ("bad-implementation", o => o["implementation"] = "half"),
            ("bad-validation", o => o["validation"] = "maybe"),
            ("bad-outcome-status", o => o["outcomeStatus"] = "great"),
            ("achieved-needs-evidence", o => o["outcomeStatus"] = "achieved"),
            ("completed-with-unverified-task", o => { o["phase"] = "completed"; o["implementation"] = "complete"; o["validation"] = "passed"; }),
            ("completed-with-incomplete-implementation", o =>
            {
                o["phase"] = "completed";
                o["validation"] = "passed";
                o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":"verified","evidence":"e"}]""");
            }),
            ("completed-with-action", o =>
            {
                o["phase"] = "completed";
                o["implementation"] = "complete";
                o["validation"] = "passed";
                o["tasks"] = JsonNode.Parse("""[{"id":"T","name":"a","state":"verified","evidence":"e"}]""");
                o["action"] = new JsonObject { ["needed"] = "x", ["blocks"] = "y" };
            }),
            ("wrong-type-for-changes", o => o["changes"] = "text"),
            ("wrong-type-for-tasks", o => o["tasks"] = 5),
            ("null-outcome", o => o["outcome"] = null)
        })
        {
            yield return WithSnapshot("heartbeat/report-invalid-" + name, Hb.Snapshot(edit)).Run(Hb.Cmd("status"));
        }
        yield return ScenarioBuilder.New("heartbeat/report-input-with-bom")
            .Run(Hb.Init())
            .Do("input", sb => sb.WriteBom("project/snap.json", Hb.Snapshot()))
            .Run(Report());
        yield return ScenarioBuilder.New("heartbeat/report-failed-report-keeps-previous-snapshot")
            .Run(Hb.Init())
            .Do("input", sb => sb.Write("project/snap.json", Hb.Snapshot()))
            .Run(Report())
            .Do("bad input", sb => sb.Write("project/snap.json", Hb.Snapshot(o => o["phase"] = "bogus")))
            .Run(Report("second"))
            .Run(Hb.Cmd("status"));

        // absolute usage
        foreach (var source in new[] { "codex-app-server", "codex-exec", "codex-goal", "claude-otel", "cursor-sdk" })
        {
            yield return Hb.Bound("heartbeat/usage-source-" + source).Run(Hb.Usage(source, "sess-1", "1000")).Run(Hb.Cmd("status"));
        }
        yield return Hb.Bound("heartbeat/usage-unknown-source").Run(Hb.Usage("openai", "sess-1", "1"));
        yield return Hb.Bound("heartbeat/usage-source-is-case-sensitive").Run(Hb.Usage("CURSOR-SDK", "sess-1", "1"));
        yield return Hb.Bound("heartbeat/usage-different-source-after-first").Run(Hb.Usage("cursor-sdk", "sess-1", "1")).Run(Hb.Usage("codex-goal", "sess-1", "2"));
        yield return Hb.Bound("heartbeat/usage-lower-absolute-ignored").Run(Hb.Usage("cursor-sdk", "sess-1", "100")).Run(Hb.Usage("cursor-sdk", "sess-1", "40")).Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/usage-higher-absolute-replaces").Run(Hb.Usage("cursor-sdk", "sess-1", "100")).Run(Hb.Usage("cursor-sdk", "sess-1", "250")).Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/usage-equal-absolute-is-accepted").Run(Hb.Usage("cursor-sdk", "sess-1", "100")).Run(Hb.Usage("cursor-sdk", "sess-1", "100")).Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/usage-zero-tokens").Run(Hb.Usage("cursor-sdk", "sess-1", "0")).Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/usage-wrong-session").Run(Hb.Usage("cursor-sdk", "other", "1"));
        yield return ScenarioBuilder.New("heartbeat/usage-unbound-run").Run(Hb.Init()).Run(Hb.Usage("cursor-sdk", "sess-1", "1"));
        yield return Hb.Bound("heartbeat/usage-negative").Run(Hb.Usage("cursor-sdk", "sess-1", "-1"));
        yield return Hb.Bound("heartbeat/usage-not-a-number").Run(Hb.Usage("cursor-sdk", "sess-1", "many"));
        yield return Hb.Bound("heartbeat/usage-max-long").Run(Hb.Usage("cursor-sdk", "sess-1", "9223372036854775807")).Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/usage-overflows-long").Run(Hb.Usage("cursor-sdk", "sess-1", "9223372036854775808"));
        yield return Hb.Bound("heartbeat/usage-missing-source").Run(Hb.Cmd("usage", "--session-id", "sess-1", "--tokens-used", "1"));
        yield return Hb.Bound("heartbeat/usage-missing-session").Run(Hb.Cmd("usage", "--source", "cursor-sdk", "--tokens-used", "1"));
        yield return Hb.Bound("heartbeat/usage-missing-tokens").Run(Hb.Cmd("usage", "--source", "cursor-sdk", "--session-id", "sess-1"));
        yield return Hb.Bound("heartbeat/usage-invalid-session-id").Run(Hb.Usage("cursor-sdk", "a\tb", "1"));
        yield return Hb.Bound("heartbeat/usage-after-replace-uses-new-session")
            .Run(Hb.Usage("cursor-sdk", "sess-1", "10"))
            .Run(Hb.Bind("sess-2", "--replace"))
            .Run(Hb.Usage("cursor-sdk", "sess-2", "5"))
            .Run(Hb.Cmd("status"));

        // codex stdin collector
        yield return Hb.Bound("heartbeat/codex-app-server-records-total")
            .RunIn(Jsonl(AppServer("sess-1", 120)), Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-app-server-lower-total-ignored")
            .RunIn(Jsonl(AppServer("sess-1", 300), AppServer("sess-1", 100), AppServer("sess-1", 400)), Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-app-server-session-filter-skips-others")
            .RunIn(Jsonl(AppServer("other", 999), AppServer("sess-1", 5)), Hb.Cmd("collect-codex", "--session-id", "sess-1"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-app-server-unbound-thread-rejected")
            .RunIn(Jsonl(AppServer("other", 999)), Hb.Cmd("collect-codex"));
        yield return ScenarioBuilder.New("heartbeat/codex-app-server-on-unbound-run")
            .Run(Hb.Init())
            .RunIn(Jsonl(AppServer("sess-1", 5)), Hb.Cmd("collect-codex"));
        yield return Hb.Bound("heartbeat/codex-app-server-negative-total-skipped-silently")
            .RunIn(Jsonl(AppServer("sess-1", -5)), Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-app-server-fractional-total-skipped")
            .RunIn("""{"method":"thread/tokenUsage/updated","params":{"threadId":"sess-1","tokenUsage":{"total":{"totalTokens":1.5}}}}""" + "\n", Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-unrelated-events-skipped")
            .RunIn(Jsonl("[1,2]", "5", "\"text\"", "{}", "{\"method\":\"other\"}", "{\"type\":5}", "{\"type\":\"item.completed\"}"), Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-empty-stdin").Run(Hb.Cmd("collect-codex"));
        yield return Hb.Bound("heartbeat/codex-blank-line-is-invalid-json").RunIn("\n", Hb.Cmd("collect-codex"));
        yield return Hb.Bound("heartbeat/codex-invalid-json-line").RunIn("not json\n", Hb.Cmd("collect-codex"));
        yield return Hb.Bound("heartbeat/codex-crlf-lines-parse").RunIn(AppServer("sess-1", 7) + "\r\n", Hb.Cmd("collect-codex")).Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-line-over-1mib").RunIn("{\"pad\":\"" + new string('x', 1024 * 1024 + 10) + "\"}\n", Hb.Cmd("collect-codex"));
        yield return Hb.Bound("heartbeat/codex-bad-session-id-option").Run(Hb.Cmd("collect-codex", "--session-id", "a\tb"));
        yield return Hb.Bound("heartbeat/codex-stream-id-too-long").Run(Hb.Cmd("collect-codex", "--stream-id", new string('s', 101)));
        yield return Hb.Bound("heartbeat/codex-stream-id-100-without-events").Run(Hb.Cmd("collect-codex", "--stream-id", new string('s', 100)));

        string[] execOk = [Line("thread.started", ",\"thread_id\":\"thr-1\""), Line("turn.started"), Line("turn.completed", ",\"usage\":{\"input_tokens\":10,\"output_tokens\":5}")];
        yield return Hb.Initialized("heartbeat/codex-exec-binds-and-adds-delta")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Initialized("heartbeat/codex-exec-same-stream-twice-counts-once")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"))
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Initialized("heartbeat/codex-exec-two-streams-add-up")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"))
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-b"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Initialized("heartbeat/codex-exec-two-turns-in-one-stream")
            .RunIn(Jsonl(execOk[0], execOk[1], execOk[2], execOk[1], execOk[2]), Hb.Cmd("collect-codex", "--stream-id", "run-a"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Initialized("heartbeat/codex-exec-session-id-matches")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a", "--session-id", "thr-1"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Initialized("heartbeat/codex-exec-session-id-differs")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a", "--session-id", "other"));
        yield return Hb.Bound("heartbeat/codex-exec-different-bound-session")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-requires-stream-id")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex"));
        yield return Hb.Initialized("heartbeat/codex-exec-usage-before-thread-started")
            .RunIn(Jsonl(execOk[2]), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-turn-failed")
            .RunIn(Jsonl(execOk[0], execOk[1], Line("turn.failed")), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-ends-before-completed-turn")
            .RunIn(Jsonl(execOk[0], execOk[1]), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-stream-id-without-any-turn")
            .RunIn(Jsonl(AppServer("x", 1)), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-completed-without-usage-leaves-turn-pending")
            .RunIn(Jsonl(execOk[0], Line("turn.completed")), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-missing-output-tokens")
            .RunIn(Jsonl(execOk[0], Line("turn.completed", ",\"usage\":{\"input_tokens\":10}")), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-negative-input-tokens")
            .RunIn(Jsonl(execOk[0], Line("turn.completed", ",\"usage\":{\"input_tokens\":-1,\"output_tokens\":1}")), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-token-sum-overflows")
            .RunIn(Jsonl(execOk[0], Line("turn.completed", ",\"usage\":{\"input_tokens\":9223372036854775807,\"output_tokens\":1}")), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-thread-id-invalid")
            .RunIn(Jsonl(Line("thread.started", ",\"thread_id\":\"a\\tb\"")), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
        yield return Hb.Initialized("heartbeat/codex-exec-thread-started-without-id-is-ignored")
            .RunIn(Jsonl(Line("thread.started")), Hb.Cmd("collect-codex"));
        yield return Hb.Initialized("heartbeat/codex-exec-thread-started-binds-even-without-stream-id")
            .RunIn(Jsonl(execOk[0], execOk[1]), Hb.Cmd("collect-codex"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-exec-same-thread-already-bound", "thr-1")
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"))
            .Run(Hb.Cmd("status"));
        yield return Hb.Bound("heartbeat/codex-exec-after-app-server-source-conflicts", "thr-1")
            .RunIn(Jsonl(AppServer("thr-1", 10)), Hb.Cmd("collect-codex"))
            .RunIn(Jsonl(execOk), Hb.Cmd("collect-codex", "--stream-id", "run-a"));
    }
}
