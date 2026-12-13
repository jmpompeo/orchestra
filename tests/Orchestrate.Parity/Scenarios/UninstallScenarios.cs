namespace Orchestrate.Parity;

public static class UninstallScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        yield return ScenarioBuilder.New("uninstall/nothing-installed-claude").Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/nothing-installed-all-rejected").Run(Fx.Uninstall("all"));
        yield return ScenarioBuilder.New("uninstall/cursor-rejected").Run(Fx.Uninstall("cursor"));
        yield return ScenarioBuilder.New("uninstall/claude-cursor-rejected").Run(Fx.Uninstall("claude,cursor"));
        yield return ScenarioBuilder.New("uninstall/bad-tool-name").Run(Fx.Uninstall("bogus"));
        yield return ScenarioBuilder.New("uninstall/tools-flag-missing-value").Run("uninstall", "--tools");
        yield return ScenarioBuilder.New("uninstall/after-install-claude").Run(Fx.Install("claude")).Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/after-install-codex").Run(Fx.Install("codex")).Run(Fx.Uninstall("codex"));
        yield return ScenarioBuilder.New("uninstall/after-install-all-both-tools").Run(Fx.Install("all")).Run(Fx.Uninstall("claude,codex"));
        yield return ScenarioBuilder.New("uninstall/claude-keeps-codex-records").Run(Fx.Install("all")).Run(Fx.Uninstall("claude")).Run("status");
        yield return ScenarioBuilder.New("uninstall/dry-run").Run(Fx.Install("claude")).Run(Fx.Uninstall("claude", "--dry-run"));
        yield return ScenarioBuilder.New("uninstall/twice").Run(Fx.Install("claude")).Run(Fx.Uninstall("claude")).Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/preserves-changed-skill")
            .Run(Fx.Install("claude"))
            .Do("user edits a skill", sb => sb.Append(Fx.CLAUDE_SKILL, "\nmine\n"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/preserves-changed-instruction-file")
            .Run(Fx.Install("claude"))
            .Do("user edits the tracked CLAUDE.md", sb => sb.Append(Fx.CLAUDE_MD, "\nmine\n"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/missing-tracked-file-is-dropped-silently")
            .Run(Fx.Install("claude"))
            .Do("user deletes a skill", sb => sb.Delete(Fx.CLAUDE_SKILL))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/stale-skill-under-root-is-a-candidate")
            .Seed(sb =>
            {
                sb.Write(Fx.STALE_CLAUDE_SKILL, "old\n");
                sb.WriteState((Fx.STALE_CLAUDE_SKILL, Sandbox.HashText("old\n")));
            })
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/untracked-skill-left-alone")
            .Seed(sb => sb.Write(Fx.CLAUDE_SKILL, "mine\n"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/state-invalid-json")
            .Seed(sb => sb.Write("state/state.json", "oops"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/state-conflicting-records")
            .Seed(sb => sb.Write("state/state.json", "{\"Version\":1,\"Files\":{\"" + Escaped(sb, Fx.CLAUDE_SKILL) + "\":\"" + new string('a', 64) + "\",\"" + Escaped(sb, Fx.CLAUDE_SKILL).ToUpperInvariant() + "\":\"" + new string('b', 64) + "\"}}"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("uninstall/state-file-is-removed-never-but-emptied")
            .Run(Fx.Install("codex"))
            .Run(Fx.Uninstall("codex"))
            .Run("status");
        yield return ScenarioBuilder.New("uninstall/extra-flags-accepted-and-ignored").Expect(Deltas.STRICT_FLAGS)
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude", "--backup", "--apply", "--print"));
        yield return ScenarioBuilder.New("uninstall/dry-run-with-preserved-file")
            .Run(Fx.Install("claude"))
            .Do("user edits a skill", sb => sb.Append(Fx.CLAUDE_SKILL, "\nmine\n"))
            .Run(Fx.Uninstall("claude", "--dry-run"))
            .Run("status");
    }

    static string Escaped(Sandbox sandbox, string rel)
    {
        return sandbox.Abs(rel).Replace("\\", "\\\\", StringComparison.Ordinal);
    }
}
