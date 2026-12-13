namespace Orchestrate.Parity;

// dispatch, help, option parsing and the small read-only commands
public static class CliScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        (string Id, string[] Args)[] simple =
        [
            ("cli/no-args", []),
            ("cli/help-long", ["--help"]),
            ("cli/help-short", ["-h"]),
            ("cli/help-word", ["help"]),
            ("cli/help-ignores-extra-args", ["--help", "bogus"]),
            ("cli/help-uppercase-is-unknown", ["HELP"]),
            ("cli/help-unknown-topic", ["help", "bogus"]),
            ("cli/help-known-topic-extra-args", ["help", "install", "extra"]),
            ("cli/install-help-with-bad-tools", ["install", "--tools", "bogus", "--help"]),
            ("cli/unknown-command", ["bogus"]),
            ("cli/unknown-command-uppercase", ["BOGUS"]),
            ("cli/unknown-option", ["status", "--bogus"]),
            ("cli/unknown-command-with-bad-option-reports-option", ["bogus", "--bad"]),
            ("cli/positional-argument-is-an-unknown-option", ["status", "extra"]),
            ("cli/version-flag-is-unknown", ["--version"]),
            ("cli/tools-missing-value", ["install", "--tools"]),
            ("cli/tools-empty-equals", ["install", "--tools="]),
            ("cli/tools-empty-string", ["install", "--tools", ""]),
            ("cli/tools-only-commas", ["install", "--tools", ",,"]),
            ("cli/tools-unknown-name", ["install", "--tools", "bogus"]),
            ("cli/tools-unknown-name-after-valid", ["install", "--tools", "codex,bogus", "--dry-run"]),
            ("cli/tools-uppercase", ["install", "--tools", "CODEX", "--dry-run"]),
            ("cli/tools-spaces-around-commas", ["install", "--tools", "codex , claude", "--dry-run"]),
            ("cli/tools-trailing-comma", ["install", "--tools", "codex,", "--dry-run"]),
            ("cli/tools-duplicate-names", ["install", "--tools", "codex,codex", "--dry-run"]),
            ("cli/tools-all-uppercase", ["install", "--tools", "ALL", "--dry-run"]),
            ("cli/tools-all-mixed-with-others", ["install", "--tools", "all,codex", "--dry-run"]),
            ("cli/tools-equals-form", ["install", "--tools=codex", "--dry-run"]),
            ("cli/tools-equals-form-uppercase-flag-is-unknown", ["install", "--TOOLS", "codex"]),
            ("cli/tools-repeated-last-wins", ["install", "--tools", "codex", "--tools", "claude", "--dry-run"]),
            ("cli/tools-value-looks-like-a-flag", ["install", "--tools", "--dry-run"]),
            ("cli/tools-value-single-dash-word", ["install", "--tools", "-x"]),
            ("cli/tools-value-dash-before-another-flag", ["install", "--tools", "--dry-run", "--backup"]),
            ("cli/tools-value-looks-like-a-flag-on-uninstall", ["uninstall", "--tools", "--dry-run"]),
            ("cli/tools-value-looks-like-a-flag-on-init-project", ["init-project", "--tools", "--apply"]),
            ("cli/help-anywhere-after-flag", ["install", "--dry-run", "--help"]),
            ("cli/help-anywhere-short-after-tools", ["uninstall", "--tools", "codex", "-h"]),
            ("cli/help-anywhere-on-models-inspect", ["models", "inspect", "--help"]),
            ("cli/help-anywhere-on-models-inspect-after-option", ["models", "inspect", "--tool", "codex", "--help"]),
            ("cli/help-anywhere-on-models-candidate-short", ["models", "candidate", "-h"]),
            ("cli/help-anywhere-on-models-candidate-after-option", ["models", "candidate", "--config", "{tmp}/c.conf", "--help"]),
            ("cli/help-anywhere-on-models-inspect-where-a-tool-value-goes", ["models", "inspect", "--tool", "--help"]),
            ("cli/help-anywhere-on-models-inspect-short-where-a-tool-value-goes", ["models", "inspect", "--tool", "-h"]),
            ("cli/help-anywhere-on-models-candidate-short-where-a-config-value-goes", ["models", "candidate", "--config", "-h"]),
            ("cli/help-anywhere-on-heartbeat-verb", ["heartbeat", "status", "--help"]),
            ("cli/help-anywhere-on-heartbeat-verb-after-dir", ["heartbeat", "status", "--dir", "{project}/run", "--help"]),
            ("cli/help-anywhere-on-heartbeat-verb-short", ["heartbeat", "init", "-h"]),
            ("cli/install-rejects-print", ["install", "--tools", "codex", "--dry-run", "--print"]),
            ("cli/install-rejects-apply-after-valid-flags", ["install", "--tools", "claude", "--dry-run", "--backup", "--apply"]),
            ("cli/uninstall-rejects-backup", ["uninstall", "--tools", "codex", "--dry-run", "--backup"]),
            ("cli/uninstall-rejects-apply", ["uninstall", "--tools", "codex", "--dry-run", "--apply"]),
            ("cli/uninstall-rejects-print", ["uninstall", "--tools", "claude", "--dry-run", "--print"]),
            ("cli/init-project-rejects-dry-run", ["init-project", "--tools", "codex", "--dry-run"]),
            ("cli/init-project-rejects-backup", ["init-project", "--tools", "codex", "--backup"]),
            ("cli/init-project-rejects-print", ["init-project", "--tools=codex", "--print"]),
            ("cli/cursor-rules-rejects-dry-run", ["cursor-rules", "--print", "--dry-run"]),
            ("cli/cursor-rules-rejects-apply", ["cursor-rules", "--apply", "--print"]),
            ("cli/cursor-rules-rejects-backup", ["cursor-rules", "--print", "--backup"]),
            ("cli/cursor-rules-rejects-tools", ["cursor-rules", "--tools", "codex"]),
            ("cli/cursor-rules-rejects-tools-equals", ["cursor-rules", "--tools=codex", "--print"]),
            ("cli/update-rejects-backup", ["update", "--dry-run", "--backup"]),
            ("cli/update-rejects-apply", ["update", "--apply", "--dry-run"]),
            ("cli/update-rejects-print", ["update", "--print"]),
            ("cli/update-rejects-tools-equals", ["update", "--tools=codex", "--dry-run"]),
            ("cli/status-rejects-backup", ["status", "--backup"]),
            ("cli/status-rejects-apply", ["status", "--apply"]),
            ("cli/status-rejects-print", ["status", "--print"]),
            ("cli/status-rejects-tools-equals", ["status", "--tools=codex"]),
            ("cli/doctor-rejects-tools", ["doctor", "--tools", "codex"]),
            ("cli/doctor-rejects-dry-run", ["doctor", "--dry-run"]),
            ("cli/unknown-command-mixed-case", ["FrobNicate"]),
            ("cli/unknown-command-with-missing-tools-value", ["frobnicate", "--tools"]),
            ("cli/unknown-command-with-valid-flags-then-a-bad-one", ["frobnicate", "--dry-run", "--bogus"]),
            ("cli/unknown-command-with-a-stray-word", ["frobnicate", "extra"]),
            ("cli/unknown-command-with-the-flag-first", ["--tools", "codex"]),
            ("cli/unknown-command-near-install", ["instal"]),
            ("cli/unknown-command-near-uninstall-uppercase", ["UNINSTAL"]),
            ("cli/unknown-command-near-status", ["statuss", "--bogus"]),
            ("cli/unknown-command-near-doctor", ["doctr"]),
            ("cli/unknown-command-near-init-project", ["init-projct"]),
            ("cli/unknown-command-near-cursor-rules", ["cursor-rule"]),
            ("cli/unknown-command-near-update", ["updat"]),
            ("cli/unknown-command-near-models", ["model"]),
            ("cli/unknown-command-near-heartbeat", ["hartbeat", "status"]),
            ("cli/unknown-command-near-help", ["hlep"]),
            ("cli/unknown-command-three-edits-away", ["tall"]),
            ("cli/unknown-command-one-letter", ["x"]),
            ("cli/unknown-command-dash-v", ["-v"]),
            ("cli/status-ignores-tools-value", ["status", "--tools", "bogus"]),
            ("cli/doctor-ignores-flags", ["doctor", "--dry-run", "--apply", "--backup", "--print"]),
            ("cli/install-ignores-apply-and-print", ["install", "--tools", "cursor", "--apply", "--print"]),
            ("cli/command-is-case-insensitive", ["Status"]),
            ("cli/heartbeat-uppercase-dispatches", ["HEARTBEAT", "status"]),
            ("cli/models-uppercase-dispatches", ["MODELS", "--help"]),
            ("cli/install-without-tools-needs-a-prompt", ["install"]),
            ("cli/init-project-without-tools-needs-a-prompt", ["init-project"]),
            ("cli/uninstall-without-tools", ["uninstall"]),
            ("cli/update-dry-run", ["update", "--dry-run"]),
            ("cli/update-unknown-option", ["update", "--bogus"]),
            ("cli/update-dry-run-ignores-tools", ["update", "--dry-run", "--tools", "bogus"]),
            ("cli/cursor-rules-print", ["cursor-rules", "--print"]),
            ("cli/cursor-rules-print-ignores-tools", ["cursor-rules", "--print", "--tools", "bogus"]),
            ("cli/cursor-rules-without-print", ["cursor-rules"]),
            ("cli/cursor-rules-print-twice", ["cursor-rules", "--print", "--print"]),
            ("cli/cursor-rules-unknown-option", ["cursor-rules", "--print", "--bogus"]),
            ("cli/doctor", ["doctor"]),
            ("cli/status-fresh", ["status"]),
            ("cli/status-dry-run-flag-accepted", ["status", "--dry-run"])
        ];
        foreach (var (id, args) in simple)
        {
            yield return ScenarioBuilder.New(id).Expect(ExpectedDeltas(id)).Run(args);
        }
        yield return ScenarioBuilder.New("cli/install-without-tools-ignores-piped-answer").RunIn("c\n", "install");
        yield return ScenarioBuilder.New("cli/init-project-without-tools-ignores-piped-answer").RunIn("all\n", "init-project");
        yield return ScenarioBuilder.New("cli/help-ignores-stdin").Expect(Deltas.HELP_TEXT).RunIn("whatever\n", "--help");

        yield return ScenarioBuilder.New("status/after-install-all").Run(Fx.Install("all")).Run("status");
        yield return ScenarioBuilder.New("status/after-install-codex").Run(Fx.Install("codex")).Run("status");
        yield return ScenarioBuilder.New("status/after-install-claude").Run(Fx.Install("claude")).Run("status");
        yield return ScenarioBuilder.New("status/counts-only-records-under-tool-roots")
            .Seed(sb => sb.WriteState(("home/.claude/a.txt", new string('a', 64)), ("home/.codex/b.txt", new string('b', 64)), ("home/.agents/skills/c.txt", new string('c', 64)), ("project/d.txt", new string('d', 64)), ("home/.claudeX/e.txt", new string('e', 64))))
            .Run("status");
        yield return ScenarioBuilder.New("status/invalid-state").Seed(sb => sb.Write("state/state.json", "{")).Run("status");
        yield return ScenarioBuilder.New("status/conflicting-state")
            .Seed(sb => sb.Write("state/state.json", "{\"Version\":1,\"Files\":{\"" + sb.Abs("home/.claude/x").Replace("\\", "\\\\", StringComparison.Ordinal) + "\":\"" + new string('a', 64) + "\",\"" + sb.Abs("home/.claude/X").Replace("\\", "\\\\", StringComparison.Ordinal) + "\":\"" + new string('b', 64) + "\"}}"))
            .Run("status");
        yield return ScenarioBuilder.New("doctor/ignores-invalid-state").Seed(sb => sb.Write("state/state.json", "{")).Run("doctor");
        yield return ScenarioBuilder.New("doctor/does-not-create-anything").Run("doctor").Run("status");
    }

    static string[] ExpectedDeltas(string id) => id switch
    {
        "cli/no-args" or "cli/help-long" or "cli/help-short" or "cli/help-word" or "cli/help-ignores-extra-args" or "cli/help-unknown-topic" or "cli/help-known-topic-extra-args" or "cli/models-uppercase-dispatches" => [Deltas.HELP_TEXT],
        "cli/version-flag-is-unknown" => [Deltas.VERSION_FLAG],
        // the pasted rules contain em dashes
        "cli/cursor-rules-print" or "cli/cursor-rules-print-twice" => [Deltas.UTF8_OUTPUT],
        "cli/unknown-command-uppercase" or "cli/unknown-command-with-bad-option-reports-option" or "cli/help-uppercase-is-unknown" or "cli/unknown-command-mixed-case"
            or "cli/unknown-command-with-missing-tools-value" or "cli/unknown-command-with-valid-flags-then-a-bad-one" or "cli/unknown-command-with-a-stray-word"
            or "cli/unknown-command-with-the-flag-first" => [Deltas.UNKNOWN_COMMAND],
        _ when id.StartsWith("cli/unknown-command-near-", StringComparison.Ordinal) => [Deltas.UNKNOWN_COMMAND],
        "cli/status-ignores-tools-value" or "cli/doctor-ignores-flags" or "cli/install-ignores-apply-and-print" or "cli/update-dry-run-ignores-tools"
            or "cli/cursor-rules-print-ignores-tools" or "cli/status-dry-run-flag-accepted" => [Deltas.STRICT_FLAGS],
        _ when id.Contains("-rejects-", StringComparison.Ordinal) => [Deltas.STRICT_FLAGS],
        "cli/install-help-with-bad-tools" or "cli/help-anywhere-after-flag" or "cli/help-anywhere-short-after-tools" or "cli/help-anywhere-on-models-inspect"
            or "cli/help-anywhere-on-models-inspect-after-option" or "cli/help-anywhere-on-models-candidate-short" or "cli/help-anywhere-on-models-candidate-after-option"
            or "cli/help-anywhere-on-models-inspect-where-a-tool-value-goes" or "cli/help-anywhere-on-models-inspect-short-where-a-tool-value-goes"
            or "cli/help-anywhere-on-models-candidate-short-where-a-config-value-goes" or "cli/help-anywhere-on-heartbeat-verb" or "cli/help-anywhere-on-heartbeat-verb-after-dir" or "cli/help-anywhere-on-heartbeat-verb-short" => [Deltas.HELP_ANYWHERE],
        "cli/tools-value-looks-like-a-flag" or "cli/tools-value-single-dash-word" or "cli/tools-value-dash-before-another-flag"
            or "cli/tools-value-looks-like-a-flag-on-uninstall" or "cli/tools-value-looks-like-a-flag-on-init-project" => [Deltas.TOOLS_VALUE],
        _ => [],
    };
}
