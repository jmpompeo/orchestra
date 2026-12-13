namespace Orchestrate.Parity;

// collect-claude: an OTLP/HTTP receiver on loopback, driven over its port
public static class HeartbeatClaudeScenarios
{
    const string JSON = "application/json";

    static string Otlp(string session = "sess-1", string type = "input", string count = "\"100\"", string countKey = "asInt", string start = "\"1000\"", string end = "\"2000\"", string temporality = "2", string metric = "claude_code.token.usage")
    {
        var startPart = start.Length == 0 ? "" : ",\"startTimeUnixNano\":" + start;
        var endPart = end.Length == 0 ? "" : ",\"timeUnixNano\":" + end;
        return "{\"resourceMetrics\":[{\"resource\":{\"attributes\":[{\"key\":\"service.name\",\"value\":{\"stringValue\":\"claude-code\"}}]},\"scopeMetrics\":[{\"metrics\":[{\"name\":\"" + metric + "\",\"sum\":{\"aggregationTemporality\":" + temporality + ",\"dataPoints\":[{\"attributes\":[{\"key\":\"session.id\",\"value\":{\"stringValue\":\"" + session + "\"}},{\"key\":\"type\",\"value\":{\"stringValue\":\"" + type + "\"}}]" + startPart + endPart + ",\"" + countKey + "\":" + count + "}]}}]}]}]}";
    }

    static HttpProbe Post(string label, string body, string contentType = JSON)
    {
        return new HttpProbe(label, "POST", "/v1/metrics", contentType, body);
    }

    static string[] Collect(params string[] extra)
    {
        return ["heartbeat", "collect-claude", "--dir", Fx.HB_DIR, "--session-id", "sess-1", "--port", "{port}", .. extra];
    }

    static ScenarioBuilder BoundRun(string id)
    {
        return Hb.Bound(id);
    }

    public static IEnumerable<Scenario> Get()
    {
        yield return BoundRun("heartbeat/claude-records-per-series-maximum")
            .Collector([
                Post("input-100", Otlp(type: "input", count: "\"100\"")),
                Post("output-50", Otlp(type: "output", count: "\"50\"")),
                Post("input-lower-80", Otlp(type: "input", count: "\"80\"")),
                Post("input-150", Otlp(type: "input", count: "\"150\"")),
                Post("same-type-new-start-window", Otlp(type: "input", count: "\"7\"", start: "\"3000\"", end: "\"4000\""))
            ], Collect())
            .Run(Hb.Cmd("status"));
        yield return BoundRun("heartbeat/claude-json-content-type-with-charset")
            .Collector([Post("charset", Otlp(), "application/json; charset=utf-8"), Post("upper-case-type", Otlp(count: "\"5\"", type: "output"), "APPLICATION/JSON")], Collect())
            .Run(Hb.Cmd("status"));
        yield return BoundRun("heartbeat/claude-count-as-double-and-number")
            .Collector([
                Post("double-integral", Otlp(count: "12.0", countKey: "asDouble")),
                Post("double-fractional", Otlp(type: "output", count: "1.5", countKey: "asDouble")),
                Post("int-as-number", Otlp(type: "cacheRead", count: "9")),
                Post("negative", Otlp(type: "cacheCreation", count: "-1"))
            ], Collect())
            .Run(Hb.Cmd("status"));
        yield return BoundRun("heartbeat/claude-all-four-token-types")
            .Collector([
                Post("input", Otlp(type: "input", count: "1")),
                Post("output", Otlp(type: "output", count: "2")),
                Post("cacheRead", Otlp(type: "cacheRead", count: "4")),
                Post("cacheCreation", Otlp(type: "cacheCreation", count: "8"))
            ], Collect())
            .Run(Hb.Cmd("status"));
        yield return BoundRun("heartbeat/claude-rejects-bad-requests")
            .Collector([
                new HttpProbe("get-metrics", "GET", "/v1/metrics", null),
                new HttpProbe("wrong-path", "POST", "/v1/traces", JSON, "{}"),
                new HttpProbe("wrong-path-trailing-slash", "POST", "/v1/metrics/", JSON, "{}"),
                Post("text-plain", "{}", "text/plain"),
                new HttpProbe("no-content-type", "POST", "/v1/metrics", null, "{}"),
                new HttpProbe("gzip-encoding", "POST", "/v1/metrics", JSON, "{}", ContentEncoding: "gzip"),
                Post("not-json", "nope"),
                Post("empty-body", ""),
                Post("json-array", "[]"),
                Post("json-string", "\"x\"")
            ], Collect());
        yield return BoundRun("heartbeat/claude-rejects-bad-samples")
            .Collector([
                Post("delta-temporality", Otlp(temporality: "1")),
                Post("string-temporality-enum", Otlp(temporality: "\"AGGREGATION_TEMPORALITY_CUMULATIVE\"")),
                Post("string-temporality-number", Otlp(temporality: "\"2\"", count: "\"3\"")),
                Post("unknown-type", Otlp(type: "reasoning")),
                Post("missing-start-time", Otlp(start: "")),
                Post("missing-end-time", Otlp(end: "")),
                Post("start-after-end", Otlp(start: "\"5000\"", end: "\"4000\"")),
                Post("zero-start-time", Otlp(start: "\"0\"")),
                Post("negative-count-string", Otlp(count: "\"-5\"")),
                Post("count-not-a-number", Otlp(count: "\"many\"")),
                Post("other-metric-is-ignored", Otlp(metric: "claude_code.cost.usage", count: "\"1\"")),
                Post("other-session-is-ignored", Otlp(session: "someone-else")),
                Post("no-resource-metrics", "{}")
            ], Collect())
            .Run(Hb.Cmd("status"));
        yield return BoundRun("heartbeat/claude-accepts-equal-start-and-end")
            .Collector([Post("equal-window", Otlp(start: "\"2000\"", end: "\"2000\""))], Collect())
            .Run(Hb.Cmd("status"));
        yield return Hb.Initialized("heartbeat/claude-unbound-run-fails-the-batch")
            .Collector([Post("unbound", Otlp())], Collect());
        yield return Hb.Bound("heartbeat/claude-different-session-batch-ignored", "bound-elsewhere")
            .Collector([Post("collector-session-differs", Otlp())], Collect());
        yield return BoundRun("heartbeat/claude-other-usage-source-conflicts")
            .Run(Hb.Usage("cursor-sdk", "sess-1", "10"))
            .Collector([Post("conflict", Otlp())], Collect())
            .Run(Hb.Cmd("status"));
        yield return BoundRun("heartbeat/claude-body-over-limit")
            .Collector([new HttpProbe("declared-too-large", "POST", "/v1/metrics", JSON, BodyBytes: new byte[4 * 1024 * 1024 + 1])], Collect());
        yield return BoundRun("heartbeat/claude-body-at-limit-is-parsed")
            .Collector([new HttpProbe("at-limit", "POST", "/v1/metrics", JSON, BodyBytes: PaddedJson(4 * 1024 * 1024))], Collect());
        yield return BoundRun("heartbeat/claude-deeply-nested-json")
            .Collector([Post("depth-65", new string('[', 65) + new string(']', 65)), Post("depth-10-array", "[[[[[[[[[[]]]]]]]]]]")], Collect());
        yield return BoundRun("heartbeat/claude-port-already-in-use")
            .Seed(sb => sb.HoldHttpPrefix())
            .Collector([], Collect());
        yield return BoundRun("heartbeat/claude-ready-line-and-second-instance-rebinds")
            .Collector([Post("first", Otlp())], Collect())
            .Collector([Post("second", Otlp(count: "\"500\""))], Collect());
        yield return Hb.Initialized("heartbeat/claude-missing-session-id").Run(Hb.Cmd("collect-claude", "--port", "9"));
        yield return Hb.Initialized("heartbeat/claude-missing-port").Run(Hb.Cmd("collect-claude", "--session-id", "s"));
        foreach (var port in new[] { "0", "-1", "65536", "99999999999", "abc", "80.5" })
        {
            yield return Hb.Initialized("heartbeat/claude-bad-port-" + port.Replace("-", "neg", StringComparison.Ordinal).Replace(".", "dot", StringComparison.Ordinal)).Run(Hb.Cmd("collect-claude", "--session-id", "s", "--port", port));
        }
        yield return Hb.Initialized("heartbeat/claude-invalid-session-id").Run(Hb.Cmd("collect-claude", "--session-id", "a\tb", "--port", "9999"));
    }

    static byte[] PaddedJson(int totalBytes)
    {
        var body = System.Text.Encoding.UTF8.GetBytes("{}");
        var padded = new byte[totalBytes];
        Array.Fill(padded, (byte)' ');
        body.CopyTo(padded, 0);
        return padded;
    }
}
