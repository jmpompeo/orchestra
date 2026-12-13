using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orchestrate.Parity;

// heartbeat command lines and state helpers
public static class Hb
{
    public const string PREFIX = "window.ORCHESTRA_HEARTBEAT = ";

    public static string[] Cmd(string verb, params string[] rest)
    {
        return ["heartbeat", verb, "--dir", Fx.HB_DIR, .. rest];
    }

    public static string[] Init(string runId = "run-1", string tasks = "3", string minutes = "60", string stale = "300", params string[] extra)
    {
        return Cmd("init", ["--run-id", runId, "--total-tasks", tasks, "--time-budget-minutes", minutes, "--stale-after-seconds", stale, .. extra]);
    }

    public static string[] Event(string task, string status, string reason, params string[] extra)
    {
        return Cmd("event", ["--task", task, "--status", status, "--reason", reason, .. extra]);
    }

    public static string[] Bind(string session, params string[] extra)
    {
        return Cmd("bind", ["--session-id", session, .. extra]);
    }

    public static string[] Usage(string source, string session, string tokens)
    {
        return Cmd("usage", "--source", source, "--session-id", session, "--tokens-used", tokens);
    }

    public static ScenarioBuilder Initialized(string id, params string[] initExtra)
    {
        return ScenarioBuilder.New(id).Run(Init(extra: initExtra));
    }

    public static ScenarioBuilder Bound(string id, string session = "sess-1")
    {
        return ScenarioBuilder.New(id).Run(Init()).Run(Bind(session));
    }

    // shift every timestamp in heartbeat.js into the past so staleness and budgets trip deterministically
    public static void Backdate(Sandbox sandbox, TimeSpan age)
    {
        var path = Fx.HB_FILE;
        var script = sandbox.Read(path);
        var node = JsonNode.Parse(script[PREFIX.Length..^1])!;
        Shift(node, age);
        sandbox.Write(path, PREFIX + node.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + ";");
    }

    public static string StartedAt(Sandbox sandbox)
    {
        var node = JsonNode.Parse(sandbox.Read(Fx.HB_FILE)[PREFIX.Length..^1])!.AsObject();
        return node["startedAt"]?.GetValue<string>() ?? "(null)";
    }

    // replace the whole state with hand-written json
    public static void WriteRaw(Sandbox sandbox, string json)
    {
        sandbox.Write(Fx.HB_FILE, PREFIX + json + ";");
    }

    // edit the recorded state json in place
    public static void Edit(Sandbox sandbox, Action<JsonObject> change)
    {
        var node = JsonNode.Parse(sandbox.Read(Fx.HB_FILE)[PREFIX.Length..^1])!.AsObject();
        change(node);
        sandbox.Write(Fx.HB_FILE, PREFIX + node.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + ";");
    }

    static void Shift(JsonNode? node, TimeSpan age)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(pair => pair.Key).ToArray())
                {
                    if (obj[key] is JsonValue value && value.TryGetValue<string>(out var text) && DateTimeOffset.TryParse(text, null, System.Globalization.DateTimeStyles.RoundtripKind, out var stamp) && text.Contains('T', StringComparison.Ordinal))
                    {
                        obj[key] = (stamp - age).ToString("O", System.Globalization.CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        Shift(obj[key], age);
                    }
                }
                break;
            case JsonArray array:
                foreach (var item in array)
                {
                    Shift(item, age);
                }
                break;
        }
    }

    public const string SNAPSHOT = """{"outcome":"Useful run snapshot","phase":"progressing","current":"Build report writer","next":"Verify fixtures","changes":["Established schema"],"tasks":[{"id":"T1","name":"Report writer","state":"in-progress","evidence":"Schema added; checks pending"}],"action":null,"implementation":"in-progress","validation":"pending","outcomeStatus":"unverified","outcomeEvidence":""}""";

    public static string Snapshot(Action<JsonObject>? change = null)
    {
        var node = JsonNode.Parse(SNAPSHOT)!.AsObject();
        change?.Invoke(node);
        return node.ToJsonString();
    }
}
