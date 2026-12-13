using System.Text.Json;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Tests;

// ported from the previous suite: models inspect and candidate are read-only and never invent evidence
public class ModelsTests
{
    static readonly AssetStore Assets = new();

    static string Config() => Assets.ReadText("models.conf");

    static string Render(string path)
    {
        var text = Assets.ReadText(path);
        foreach (var line in Config().Split('\n'))
        {
            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length == 2 && !pair[0].StartsWith('#'))
            {
                text = text.Replace("@@" + pair[0] + "@@", pair[1]);
            }
        }
        return text;
    }

    static string InstallWorker(Sandbox sandbox)
    {
        var agentRoot = sandbox.HomeFile(".codex", "agents");
        Directory.CreateDirectory(agentRoot);
        var installed = Path.Combine(agentRoot, "workflow_worker.toml");
        File.WriteAllText(installed, Render("global/codex/agents/workflow_worker.toml.tmpl"));
        return installed;
    }

    static string Write(Sandbox sandbox, string name, string content)
    {
        var path = Path.Combine(sandbox.Root, name);
        Directory.CreateDirectory(sandbox.Root);
        File.WriteAllText(path, content);
        return path;
    }

    [Test]
    public async Task A_missing_installation_is_reported_and_never_created()
    {
        using var sandbox = Sandbox.Create();

        var missing = await sandbox.RunAsync("models", "inspect", "--tool", "codex");

        await Check.That(missing.ExitCode == 0 && missing.Stdout.Contains("installed=missing", StringComparison.Ordinal) && missing.Stdout.Contains("runtime-reported=unavailable", StringComparison.Ordinal) && missing.Stdout.Contains("advisory only", StringComparison.Ordinal), "missing installed and unavailable evidence");
        await Check.That(!Directory.Exists(sandbox.HomeFile(".codex")), "inspection never creates installation");
    }

    [Test]
    public async Task Drift_is_reported_separately_from_the_assignment()
    {
        using var sandbox = Sandbox.Create();
        var installed = InstallWorker(sandbox);
        var expected = File.ReadAllText(installed);

        await Check.That((await sandbox.RunAsync("models", "inspect", "--tool", "codex")).Stdout.Contains("drift=matched; assignment=matched", StringComparison.Ordinal), "rendered matches installed");
        File.WriteAllText(installed, expected + "\n# local modification\n");
        await Check.That((await sandbox.RunAsync("models", "inspect", "--tool", "codex")).Stdout.Contains("drift=full-file modified; assignment=matched", StringComparison.Ordinal), "full file drift independent from assignment");
        File.WriteAllText(installed, expected.Replace("model_reasoning_effort = \"medium\"", "model_reasoning_effort = \"high\""));
        await Check.That((await sandbox.RunAsync("models", "inspect", "--tool", "codex")).Stdout.Contains("installed effort=high; drift=full-file modified; assignment=stale/overridden assignment", StringComparison.Ordinal), "effort drift");
        File.WriteAllText(installed, expected.Replace("model = ", "model = \"other\" # "));
        await Check.That((await sandbox.RunAsync("models", "inspect", "--tool", "codex")).Stdout.Contains("stale/overridden assignment", StringComparison.Ordinal), "model override drift");
    }

    [Test]
    public async Task Explicit_reports_keep_identity_stage_and_provenance()
    {
        using var sandbox = Sandbox.Create();
        var observations = new[]
        {
            new { tool = "codex", sessionId = "session-a", role = "worker", source = "user-log", stage = "runtime-reported", model = "reported-model", effort = "low" },
            new { tool = "codex", sessionId = "session-a", role = "worker", source = "request", stage = "requested", model = "requested-model", effort = "medium" },
        };
        var evidence = Write(sandbox, "evidence.json", JsonSerializer.Serialize(new { observations }));

        var reported = await sandbox.RunAsync("models", "inspect", "--tool", "codex", "--evidence", evidence);

        await Check.That(reported.ExitCode == 0 && reported.Stdout.Contains("runtime-reported=reported-model; effort=low; session=session-a; role=worker; source=user-log; reported/unverified", StringComparison.Ordinal) && reported.Stdout.Contains("requested=requested-model", StringComparison.Ordinal), "explicit reports preserve identity, stage, provenance");
    }

    [Test]
    [Arguments("tool")]
    [Arguments("sessionId")]
    [Arguments("role")]
    [Arguments("source")]
    [Arguments("stage")]
    [Arguments("model")]
    public async Task A_missing_evidence_field_is_rejected(string field)
    {
        using var sandbox = Sandbox.Create();
        var fields = new Dictionary<string, string> { ["tool"] = "codex", ["sessionId"] = "s", ["role"] = "worker", ["source"] = "log", ["stage"] = "runtime-reported", ["model"] = "m", ["effort"] = "medium" };
        fields.Remove(field);
        var evidence = Write(sandbox, "evidence.json", JsonSerializer.Serialize(new { observations = new[] { fields } }));

        var run = await sandbox.RunAsync("models", "inspect", "--tool", "codex", "--evidence", evidence);

        await Check.That(run.ExitCode == 2, "missing evidence " + field + " rejected");
        await Assert.That(run.Stderr).IsEqualTo($"Error: Each observation requires explicit {field} identity/value." + Environment.NewLine);
    }

    [Test]
    public async Task Missing_or_null_effort_is_unavailable_and_tokens_are_not_identity()
    {
        using var sandbox = Sandbox.Create();
        var evidence = Write(sandbox, "evidence.json", "{\"observations\":[{\"tool\":\"codex\",\"sessionId\":\"s\",\"role\":\"orchestrator\",\"source\":\"turn-request\",\"stage\":\"requested\",\"model\":\"m\",\"effort\":null}]}");
        await Check.That((await sandbox.RunAsync("models", "inspect", "--tool", "codex", "--evidence", evidence)).Stdout.Contains("requested=m; effort=unavailable", StringComparison.Ordinal), "missing runtime effort is unavailable");
        File.WriteAllText(evidence, "{\"totalTokens\":999}");
        await Check.That((await sandbox.RunAsync("models", "inspect", "--tool", "codex", "--evidence", evidence)).ExitCode == 2, "tokens alone are not identity evidence");
        File.WriteAllText(evidence, "{");
        var malformed = await sandbox.RunAsync("models", "inspect", "--tool", "codex", "--evidence", evidence);
        await Check.That(malformed.ExitCode == 2, "malformed evidence rejected");
        await Assert.That(malformed.Stderr).StartsWith("Error: ");
    }

    [Test]
    public async Task Candidate_checks_stay_static_and_change_nothing()
    {
        using var sandbox = Sandbox.Create();
        var installed = InstallWorker(sandbox);
        var candidate = Write(sandbox, "candidate.conf", Config().Replace("CODEX_WORKER_MODEL=", "CODEX_WORKER_MODEL=candidate-"));
        var before = File.ReadAllText(installed);

        var proposed = await sandbox.RunAsync("models", "candidate", "--config", candidate);

        await Check.That(proposed.ExitCode == 0 && proposed.Stdout.Contains("codex/worker: CHANGED", StringComparison.Ordinal) && proposed.Stdout.Contains("Static compatibility does not prove runtime compatibility", StringComparison.Ordinal) && proposed.Stdout.Contains("Experiment results: unavailable", StringComparison.Ordinal), "candidate checks remain static");
        await Check.That(File.ReadAllText(installed) == before, "candidate does not mutate installed files");
    }

    [Test]
    public async Task Evaluation_reports_keep_failures_and_unverified_provenance()
    {
        using var sandbox = Sandbox.Create();
        var candidate = Write(sandbox, "candidate.conf", Config().Replace("CODEX_WORKER_MODEL=", "CODEX_WORKER_MODEL=candidate-"));
        var comparison = new { matchedTasks = 1, variants = new { baseline = new { attempts = 1, failed = 0, retried = 0, acceptedTasks = 1, deterministicPassedTasks = 1 }, candidate = new { attempts = 2, failed = 1, retried = 1, acceptedTasks = 0, deterministicPassedTasks = 0 } }, metrics = new { }, targets = new { status = "unavailable" } };
        var evidence = Write(sandbox, "results.json", JsonSerializer.Serialize(new { version = 1, evidence = "recorded-trials", pooled = comparison, combined = comparison, batches = new { model = comparison }, heldOut = comparison, unmatched = Array.Empty<string>() }));

        var evaluated = await sandbox.RunAsync("models", "candidate", "--config", candidate, "--results", evidence);

        await Check.That(evaluated.ExitCode == 0 && evaluated.Stdout.Contains("reported/unverified", StringComparison.Ordinal) && evaluated.Stdout.Contains("readiness to adopt", StringComparison.Ordinal) && evaluated.Stdout.Contains("batch model", StringComparison.Ordinal), "evaluation reports retain failure outcomes and unverified provenance");
        File.WriteAllText(evidence, File.ReadAllText(evidence).Replace("recorded-trials", "synthetic-fixture-only"));
        await Check.That((await sandbox.RunAsync("models", "candidate", "--config", candidate, "--results", evidence)).Stdout.Contains("Synthetic fixture only", StringComparison.Ordinal), "synthetic evaluations cannot establish productivity");
        File.WriteAllText(evidence, "{\"version\":1}");
        await Check.That((await sandbox.RunAsync("models", "candidate", "--config", candidate, "--results", evidence)).ExitCode == 2, "invalid evaluation report rejected");
    }

    [Test]
    public async Task Malformed_candidates_are_rejected()
    {
        using var sandbox = Sandbox.Create();
        var config = Config();
        var candidate = Path.Combine(sandbox.Root, "candidate.conf");
        Directory.CreateDirectory(sandbox.Root);

        foreach (var invalid in new[] { config + "\nCODEX_WORKER_MODEL=duplicate", config.Replace("CODEX_WORKER_MODEL=", "UNKNOWN_MODEL="), config.Replace("CODEX_WORKER_MODEL=", "CODEX_WORKER_MODEL=bad value ") })
        {
            File.WriteAllText(candidate, invalid);
            await Check.That((await sandbox.RunAsync("models", "candidate", "--config", candidate)).ExitCode == 2, "malformed candidate rejected");
        }
    }

    [Test]
    public async Task Invalid_flags_are_rejected_with_the_previous_messages()
    {
        using var sandbox = Sandbox.Create();
        var cases = new (string[] Args, string Message)[]
        {
            (["inspect"], "models inspect requires --tool codex|claude."),
            (["inspect", "--tool", "cursor"], "--tool must be codex or claude."),
            (["inspect", "--tool"], "--tool requires a value."),
            (["inspect", "--tool", "codex", "--config", "c.conf"], "Unknown models option '--config'."),
            (["candidate"], "models candidate requires --config PATH."),
            (["candidate", "--apply"], "Unknown models option '--apply'."),
            (["inspect", "--tool", "codex", "--tool", "claude"], "Duplicate option '--tool'."),
            (["inspect", "--tool=codex"], "Unknown models option '--tool=codex'."),
            (["bogus"], "Unknown models command 'bogus'."),
        };

        foreach (var (args, message) in cases)
        {
            var run = await sandbox.RunAsync(["models", .. args]);

            await Check.That(run.ExitCode == 2, "invalid flags rejected: " + string.Join(' ', args));
            await Assert.That(run.Stderr).IsEqualTo($"Error: {message}" + Environment.NewLine);
            await Assert.That(run.Stdout).IsEmpty();
        }
    }

    [Test]
    public async Task Claude_does_not_invent_template_effort()
    {
        using var sandbox = Sandbox.Create();

        var claude = await sandbox.RunAsync("models", "inspect", "--tool", "claude");

        await Check.That(claude.ExitCode == 0 && claude.Stdout.Contains("rendered effort=unavailable", StringComparison.Ordinal), "Claude does not invent template effort");
    }
}
