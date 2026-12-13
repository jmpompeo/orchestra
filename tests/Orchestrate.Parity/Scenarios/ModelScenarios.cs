namespace Orchestrate.Parity;

public static class ModelScenarios
{
    // mirrors the bundled models.conf assignments so "unchanged" lines are pinned against the real file
    // raw literals take the source file line endings, so pin them to lf
    static readonly string CONF = RAW_CONF.ReplaceLineEndings("\n");

    const string RAW_CONF = """
        # comment line

        CODEX_ORCHESTRATOR_MODEL=gpt-6.1-sol
        CODEX_REVIEWER_MODEL=gpt-6.1-sol
        CODEX_WORKER_MODEL=gpt-6.1-sol
        CODEX_EXPLORER_MODEL=gpt-6-luna
        CODEX_VERIFIER_MODEL=gpt-6-luna

        CLAUDE_ORCHESTRATOR_MODEL=claude-opus-5-5
        CLAUDE_REVIEWER_MODEL=claude-opus-5-5
        CLAUDE_WORKER_MODEL=claude-sonnet-5-5
        CLAUDE_EXPLORER_MODEL=claude-haiku-5-5
        CLAUDE_VERIFIER_MODEL=claude-haiku-5-5
        """;

    const string COMPARISON = """{"matchedTasks":1,"variants":{"baseline":{"attempts":1,"failed":0,"retried":0,"acceptedTasks":1,"deterministicPassedTasks":1},"candidate":{"attempts":2,"failed":1,"retried":1,"acceptedTasks":0,"deterministicPassedTasks":0}},"metrics":{"cost":{"delta":1}},"targets":{"status":"unavailable"}}""";

    static string Report(string evidence = "recorded-trials", string version = "1") =>
        "{\"version\":" + version + ",\"evidence\":\"" + evidence + "\",\"pooled\":" + COMPARISON + ",\"combined\":" + COMPARISON + ",\"batches\":{\"model\":" + COMPARISON + "},\"heldOut\":" + COMPARISON + ",\"unmatched\":[]}";

    static string Observation(string tool = "codex", string role = "worker", string stage = "runtime-reported", string model = "reported-model", string? effort = "low", string session = "session-a", string source = "user-log") =>
        "{\"tool\":\"" + tool + "\",\"sessionId\":\"" + session + "\",\"role\":\"" + role + "\",\"source\":\"" + source + "\",\"stage\":\"" + stage + "\",\"model\":\"" + model + "\"" + (effort is null ? "" : ",\"effort\":\"" + effort + "\"") + "}";

    static string Evidence(params string[] observations) => "{\"observations\":[" + string.Join(',', observations) + "]}";

    public static IEnumerable<Scenario> Get()
    {
        foreach (var help in new[] { new string[] { }, ["help"], ["--help"], ["-h"], ["help", "extra"] })
        {
            yield return ScenarioBuilder.New("models/help-" + (help.Length == 0 ? "no-args" : string.Join('-', help))).Expect(Deltas.HELP_TEXT).Run(["models", .. help]);
        }
        yield return ScenarioBuilder.New("models/unknown-subcommand").Run("models", "bogus");
        yield return ScenarioBuilder.New("models/subcommand-is-case-sensitive").Run("models", "INSPECT", "--tool", "codex");

        yield return ScenarioBuilder.New("models/inspect-codex-nothing-installed").Run("models", "inspect", "--tool", "codex");
        yield return ScenarioBuilder.New("models/inspect-claude-nothing-installed").Run("models", "inspect", "--tool", "claude");
        yield return ScenarioBuilder.New("models/inspect-requires-tool").Run("models", "inspect");
        yield return ScenarioBuilder.New("models/inspect-rejects-cursor").Run("models", "inspect", "--tool", "cursor");
        yield return ScenarioBuilder.New("models/inspect-tool-is-case-sensitive").Run("models", "inspect", "--tool", "CODEX");
        yield return ScenarioBuilder.New("models/inspect-tool-missing-value").Run("models", "inspect", "--tool");
        yield return ScenarioBuilder.New("models/inspect-tool-value-is-a-flag").Run("models", "inspect", "--tool", "--evidence");
        yield return ScenarioBuilder.New("models/inspect-tool-blank-value").Run("models", "inspect", "--tool", " ");
        yield return ScenarioBuilder.New("models/inspect-duplicate-tool").Run("models", "inspect", "--tool", "codex", "--tool", "claude");
        yield return ScenarioBuilder.New("models/inspect-rejects-config-flag").Run("models", "inspect", "--tool", "codex", "--config", "x");
        yield return ScenarioBuilder.New("models/inspect-unknown-flag").Run("models", "inspect", "--tool", "codex", "--bogus", "x");
        yield return ScenarioBuilder.New("models/inspect-flag-equals-form-is-unknown").Run("models", "inspect", "--tool=codex");

        yield return ScenarioBuilder.New("models/inspect-codex-installed-matches").Run(Fx.Install("codex")).Run("models", "inspect", "--tool", "codex");
        yield return ScenarioBuilder.New("models/inspect-claude-installed-matches").Run(Fx.Install("claude")).Run("models", "inspect", "--tool", "claude");
        yield return ScenarioBuilder.New("models/inspect-codex-full-file-drift")
            .Run(Fx.Install("codex"))
            .Do("user appends to an agent", sb => sb.Append(Fx.CODEX_AGENT, "\n# local\n"))
            .Run("models", "inspect", "--tool", "codex");
        yield return ScenarioBuilder.New("models/inspect-codex-effort-drift")
            .Run(Fx.Install("codex"))
            .Do("change the effort", sb => sb.Write(Fx.CODEX_AGENT, sb.Read(Fx.CODEX_AGENT).Replace("model_reasoning_effort = \"medium\"", "model_reasoning_effort = \"high\"", StringComparison.Ordinal)))
            .Run("models", "inspect", "--tool", "codex");
        yield return ScenarioBuilder.New("models/inspect-codex-model-override")
            .Run(Fx.Install("codex"))
            .Do("override the model", sb => sb.Write(Fx.CODEX_AGENT, sb.Read(Fx.CODEX_AGENT).Replace("model = ", "model = \"other\" # ", StringComparison.Ordinal)))
            .Run("models", "inspect", "--tool", "codex");
        yield return ScenarioBuilder.New("models/inspect-claude-model-drift")
            .Run(Fx.Install("claude"))
            .Do("change the model", sb => sb.Write(Fx.CLAUDE_AGENT, sb.Read(Fx.CLAUDE_AGENT).Replace("claude-sonnet-5-5", "claude-other", StringComparison.Ordinal)))
            .Run("models", "inspect", "--tool", "claude");
        yield return ScenarioBuilder.New("models/inspect-claude-without-frontmatter")
            .Run(Fx.Install("claude"))
            .Do("strip the front matter", sb => sb.Write(Fx.CLAUDE_AGENT, "no front matter\n"))
            .Run("models", "inspect", "--tool", "claude");
        yield return ScenarioBuilder.New("models/inspect-claude-crlf-installed")
            .Run(Fx.Install("claude"))
            .Do("convert to crlf", sb => sb.Write(Fx.CLAUDE_AGENT, sb.Read(Fx.CLAUDE_AGENT).Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal)))
            .Run("models", "inspect", "--tool", "claude");
        yield return ScenarioBuilder.New("models/inspect-installed-path-is-a-directory")
            .Seed(sb => sb.Mkdir(Fx.CODEX_AGENT))
            .Run("models", "inspect", "--tool", "codex");

        yield return ScenarioBuilder.New("models/inspect-evidence-all-stages")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(
                Observation(stage: "selected", model: "m-selected", effort: "low"),
                Observation(stage: "requested", model: "m-requested", effort: "medium"),
                Observation(stage: "runtime-reported", model: "m-runtime", effort: null),
                Observation(stage: "runtime-reported", model: "m-second", effort: "high", session: "session-b", source: "other-log"),
                Observation(role: "orchestrator", stage: "requested", model: "m-orch"),
                Observation(tool: "claude", model: "ignored-for-codex"))))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-claude-side")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(tool: "claude", role: "reviewer", stage: "selected", model: "claude-x"))))
            .Run("models", "inspect", "--tool", "claude", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-empty-array")
            .Seed(sb => sb.Write("project/evidence.json", "{\"observations\":[]}"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-missing-file").Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/nope.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-malformed-json")
            .Seed(sb => sb.Write("project/evidence.json", "{"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-empty-file")
            .Seed(sb => sb.Write("project/evidence.json", ""))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-not-an-object")
            .Seed(sb => sb.Write("project/evidence.json", "[1]"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-token-totals-only")
            .Seed(sb => sb.Write("project/evidence.json", "{\"totalTokens\":999}"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-observations-not-array")
            .Seed(sb => sb.Write("project/evidence.json", "{\"observations\":{}}"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        foreach (var field in new[] { "tool", "sessionId", "role", "source", "stage", "model" })
        {
            yield return ScenarioBuilder.New("models/inspect-evidence-missing-" + field)
                .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation()).Replace(Observation(), RemoveField(Observation(), field), StringComparison.Ordinal)))
                .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        }
        yield return ScenarioBuilder.New("models/inspect-evidence-observation-not-an-object")
            .Seed(sb => sb.Write("project/evidence.json", "{\"observations\":[5]}"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-blank-model")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(model: " "))))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-control-character")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(model: "bad\\u0007model"))))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-invalid-role")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(role: "janitor"))))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-invalid-stage")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(stage: "guessed"))))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-invalid-tool")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(tool: "cursor"))))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-effort-not-a-string")
            .Seed(sb => sb.Write("project/evidence.json", "{\"observations\":[{\"tool\":\"codex\",\"sessionId\":\"s\",\"role\":\"worker\",\"source\":\"x\",\"stage\":\"requested\",\"model\":\"m\",\"effort\":5}]}"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-with-installed-agents")
            .Seed(sb => sb.Write("project/evidence.json", Evidence(Observation(stage: "requested", model: "m-requested"))))
            .Run(Fx.Install("codex"))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json");
        yield return ScenarioBuilder.New("models/inspect-evidence-duplicate-flag")
            .Seed(sb => sb.Write("project/evidence.json", Evidence()))
            .Run("models", "inspect", "--tool", "codex", "--evidence", "{project}/evidence.json", "--evidence", "{project}/evidence.json");

        yield return ScenarioBuilder.New("models/candidate-requires-config").Run("models", "candidate");
        yield return ScenarioBuilder.New("models/candidate-unchanged-both-tools")
            .Seed(sb => sb.Write("project/cand.conf", CONF))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-worker-changed")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CODEX_WORKER_MODEL=gpt-6.1-sol", "CODEX_WORKER_MODEL=candidate-sol", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-orchestrator-changed-has-no-render")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CLAUDE_ORCHESTRATOR_MODEL=claude-opus-5-5", "CLAUDE_ORCHESTRATOR_MODEL=claude-new", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "claude");
        yield return ScenarioBuilder.New("models/candidate-tool-filter-codex")
            .Seed(sb => sb.Write("project/cand.conf", CONF))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex");
        yield return ScenarioBuilder.New("models/candidate-tool-filter-invalid")
            .Seed(sb => sb.Write("project/cand.conf", CONF))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "cursor");
        yield return ScenarioBuilder.New("models/candidate-crlf-config-with-comments")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("\n", "\r\n", StringComparison.Ordinal) + "\r\n   # indented comment\r\n"))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex");
        yield return ScenarioBuilder.New("models/candidate-missing-config-file").Run("models", "candidate", "--config", "{project}/nope.conf");
        yield return ScenarioBuilder.New("models/candidate-missing-assignment")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CLAUDE_VERIFIER_MODEL=claude-haiku-5-5", "", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-duplicate-assignment")
            .Seed(sb => sb.Write("project/cand.conf", CONF + "\nCODEX_WORKER_MODEL=other"))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-unknown-key")
            .Seed(sb => sb.Write("project/cand.conf", CONF + "\nCURSOR_WORKER_MODEL=x"))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-bad-value-characters")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CODEX_WORKER_MODEL=gpt-6.1-sol", "CODEX_WORKER_MODEL=bad value", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-value-starts-with-dash")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CODEX_WORKER_MODEL=gpt-6.1-sol", "CODEX_WORKER_MODEL=-x", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-model-ids-with-slash-colon-dot")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CODEX_WORKER_MODEL=gpt-6.1-sol", "CODEX_WORKER_MODEL=vendor/model:tag.1", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex");
        yield return ScenarioBuilder.New("models/candidate-line-without-equals")
            .Seed(sb => sb.Write("project/cand.conf", CONF + "\nJUSTAWORD"))
            .Run("models", "candidate", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-spaces-around-equals-are-trimmed")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CODEX_WORKER_MODEL=gpt-6.1-sol", "CODEX_WORKER_MODEL = spaced-model", StringComparison.Ordinal)))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex");
        yield return ScenarioBuilder.New("models/candidate-rejects-evidence-flag")
            .Seed(sb => sb.Write("project/cand.conf", CONF))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--evidence", "x");
        yield return ScenarioBuilder.New("models/candidate-duplicate-config-flag")
            .Seed(sb => sb.Write("project/cand.conf", CONF))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--config", "{project}/cand.conf");
        yield return ScenarioBuilder.New("models/candidate-never-touches-installed")
            .Seed(sb => sb.Write("project/cand.conf", CONF.Replace("CODEX_WORKER_MODEL=gpt-6.1-sol", "CODEX_WORKER_MODEL=candidate-sol", StringComparison.Ordinal)))
            .Run(Fx.Install("codex"))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex");

        yield return ScenarioBuilder.New("models/candidate-results-recorded-trials")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report());
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-synthetic")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report("synthetic-fixture-only"));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--tool", "codex", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-unknown-evidence")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report("guess"));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-wrong-version")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report(version: "2"));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-version-not-a-number")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report(version: "\"1\""));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-only-version")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", "{\"version\":1}");
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-negative-count")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report().Replace("\"failed\":1", "\"failed\":-1", StringComparison.Ordinal));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-missing-variant-key")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report().Replace("\"retried\":1,", "", StringComparison.Ordinal));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-negative-matched-tasks")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report().Replace("\"matchedTasks\":1", "\"matchedTasks\":-3", StringComparison.Ordinal));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-zero-matched-tasks")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", Report().Replace("\"matchedTasks\":1", "\"matchedTasks\":0", StringComparison.Ordinal));
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-malformed-json")
            .Seed(sb =>
            {
                sb.Write("project/cand.conf", CONF);
                sb.Write("project/results.json", "{");
            })
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/results.json");
        yield return ScenarioBuilder.New("models/candidate-results-missing-file")
            .Seed(sb => sb.Write("project/cand.conf", CONF))
            .Run("models", "candidate", "--config", "{project}/cand.conf", "--results", "{project}/nope.json");
    }

    static string RemoveField(string json, string field)
    {
        return System.Text.RegularExpressions.Regex.Replace(json, "\"" + field + "\":\"[^\"]*\",?", "").Replace(",}", "}", StringComparison.Ordinal);
    }
}
