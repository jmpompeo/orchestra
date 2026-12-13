namespace Orchestrate.Parity;

public static class InstallScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        foreach (var tools in new[] { "codex", "claude", "cursor", "all", "codex,claude", "claude,cursor" })
        {
            yield return ScenarioBuilder.New("install/fresh-" + tools.Replace(',', '-')).Run(Fx.Install(tools));
        }
        yield return ScenarioBuilder.New("install/dry-run-codex").Run(Fx.Install("codex", "--dry-run"));
        yield return ScenarioBuilder.New("install/dry-run-all").Run(Fx.Install("all", "--dry-run"));
        yield return ScenarioBuilder.New("install/backup-flag-on-fresh").Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("install/rerun-unchanged-all").Run(Fx.Install("all")).Run(Fx.Install("all"));
        yield return ScenarioBuilder.New("install/claude-then-codex").Run(Fx.Install("claude")).Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("install/dry-run-after-install").Run(Fx.Install("claude")).Run(Fx.Install("claude", "--dry-run"));

        yield return ScenarioBuilder.New("install/update-owned-skill")
            .Run(Fx.Install("claude"))
            .Do("age the skill to an older owned version", sb => Fx.AgeOwnedFile(sb, Fx.CLAUDE_SKILL, "old skill text\n"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/update-owned-skill-dry-run")
            .Run(Fx.Install("claude"))
            .Do("age the skill to an older owned version", sb => Fx.AgeOwnedFile(sb, Fx.CLAUDE_SKILL, "old skill text\n"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/update-owned-agent-template")
            .Run(Fx.Install("codex"))
            .Do("age the rendered agent file", sb => Fx.AgeOwnedFile(sb, Fx.CODEX_AGENT, "old = 1\n"))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("install/update-owned-codex-skill")
            .Run(Fx.Install("codex"))
            .Do("age the skill", sb => Fx.AgeOwnedFile(sb, Fx.CODEX_SKILL, "old\n"))
            .Run(Fx.Install("all"));

        yield return ScenarioBuilder.New("install/user-modified-skill-conflict")
            .Run(Fx.Install("claude"))
            .Do("user edits the skill", sb => sb.Append(Fx.CLAUDE_SKILL, "\nmy note\n"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/user-modified-skill-backup")
            .Run(Fx.Install("claude"))
            .Do("user edits the skill", sb => sb.Append(Fx.CLAUDE_SKILL, "\nmy note\n"))
            .Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("install/user-modified-skill-backup-dry-run")
            .Run(Fx.Install("claude"))
            .Do("user edits the skill", sb => sb.Append(Fx.CLAUDE_SKILL, "\nmy note\n"))
            .Run(Fx.Install("claude", "--backup", "--dry-run"));
        yield return ScenarioBuilder.New("install/user-modified-dry-run-conflict")
            .Run(Fx.Install("claude"))
            .Do("user edits the skill", sb => sb.Append(Fx.CLAUDE_SKILL, "\nmy note\n"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/user-modified-agent-backup")
            .Run(Fx.Install("claude"))
            .Do("user edits the agent file", sb => sb.Append(Fx.CLAUDE_AGENT, "\n# mine\n"))
            .Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("install/untracked-existing-skill-conflict")
            .Seed(sb => sb.Write(Fx.CLAUDE_SKILL, "my own skill\n"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/untracked-existing-skill-backup")
            .Seed(sb => sb.Write(Fx.CLAUDE_SKILL, "my own skill\n"))
            .Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("install/untracked-existing-agent-conflict")
            .Seed(sb => sb.Write(Fx.CODEX_AGENT, "mine = true\n"))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("install/identical-but-unowned-stays-unowned")
            .Run(Fx.Install("claude"))
            .Do("forget ownership (legacy installer result)", sb => sb.Delete("state/state.json"))
            .Run(Fx.Install("claude"))
            .Run("status");
        yield return ScenarioBuilder.New("install/state-hash-refreshed-for-owned-unchanged")
            .Run(Fx.Install("claude"))
            .Do("record a wrong hash for an unchanged file", sb => sb.TrackInState(Fx.CLAUDE_SKILL, new string('0', 64)))
            .Run(Fx.Install("claude"));

        yield return ScenarioBuilder.New("install/state-dir-is-a-file")
            .Seed(sb => sb.Write("state", "not a directory"))
            .Run(Fx.Install("claude", "--dry-run"))
            .Run(Fx.Install("cursor"))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("install/state-invalid-json")
            .Seed(sb => sb.Write("state/state.json", "{not json"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/state-empty-file")
            .Seed(sb => sb.Write("state/state.json", ""))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/state-json-array")
            .Seed(sb => sb.Write("state/state.json", "[]"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/state-trailing-garbage")
            .Seed(sb => sb.Write("state/state.json", "{\"Version\":1,\"Files\":{}} x"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/state-null-literal-is-empty")
            .Seed(sb => sb.Write("state/state.json", "null"))
            .Run(Fx.Install("cursor"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/state-missing-files-crashes").Expect(Deltas.CRASH_EXIT_CODE)
            .Seed(sb => sb.Write("state/state.json", "{}"))
            .RunCrash(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/state-null-files-crashes").Expect(Deltas.CRASH_EXIT_CODE)
            .Seed(sb => sb.Write("state/state.json", "{\"Version\":1,\"Files\":null}"))
            .RunCrash(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("install/state-lowercase-keys").Expect(Deltas.CRASH_EXIT_CODE)
            .Seed(sb => sb.Write("state/state.json", "{\"version\":1,\"files\":{}}"))
            .RunCrash(Fx.Install("cursor"));
        yield return ScenarioBuilder.New("install/state-extra-properties-and-version")
            .Seed(sb => sb.Write("state/state.json", "{\"Version\":7,\"Files\":{},\"Extra\":true}"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/state-with-bom")
            .Seed(sb => sb.WriteBom("state/state.json", "{\"Version\":1,\"Files\":{}}"))
            .Run(Fx.Install("cursor"));
        yield return ScenarioBuilder.New("install/state-conflicting-records")
            .Seed(sb => sb.Write("state/state.json", ConflictingState(sb)))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/state-case-duplicates-same-hash-collapse")
            .Seed(sb => sb.Write("state/state.json", CaseDuplicateState(sb)))
            .Run(Fx.Install("cursor"));

        yield return ScenarioBuilder.New("install/stale-skill-removed-claude")
            .Seed(sb => StaleSkill(sb, Fx.STALE_CLAUDE_SKILL, "stale text\n", changed: false))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/stale-skill-removed-codex")
            .Seed(sb => StaleSkill(sb, Fx.STALE_CODEX_SKILL, "stale text\n", changed: false))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("install/stale-skill-changed-preserved")
            .Seed(sb => StaleSkill(sb, Fx.STALE_CLAUDE_SKILL, "stale text\n", changed: true))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/stale-skill-missing-file")
            .Seed(sb =>
            {
                sb.WriteState((Fx.STALE_CLAUDE_SKILL, new string('a', 64)));
            })
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/stale-skill-is-directory")
            .Seed(sb =>
            {
                sb.Mkdir(Fx.STALE_CLAUDE_SKILL);
                sb.WriteState((Fx.STALE_CLAUDE_SKILL, new string('a', 64)));
            })
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/stale-skill-other-tool-untouched")
            .Seed(sb => StaleSkill(sb, Fx.STALE_CLAUDE_SKILL, "stale text\n", changed: false))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("install/stale-skill-dry-run-keeps-everything")
            .Seed(sb => StaleSkill(sb, Fx.STALE_CLAUDE_SKILL, "stale text\n", changed: false))
            .Run(Fx.Install("claude", "--dry-run"))
            .Run("status");
        yield return ScenarioBuilder.New("install/stale-record-outside-skill-roots-kept")
            .Seed(sb =>
            {
                sb.Write("home/.claude/agents/old-agent.md", "stale agent\n");
                sb.WriteState(("home/.claude/agents/old-agent.md", Sandbox.HashText("stale agent\n")));
            })
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("install/stale-skill-installed-twice-then-reconciled")
            .Run(Fx.Install("all"))
            .Do("an older install owned an extra skill", sb =>
            {
                sb.Write(Fx.STALE_CLAUDE_SKILL, "older\n");
                sb.TrackInState(Fx.STALE_CLAUDE_SKILL, sb.Sha(Fx.STALE_CLAUDE_SKILL));
            })
            .Run(Fx.Install("claude"))
            .Run(Fx.Install("claude"));
    }

    static void StaleSkill(Sandbox sandbox, string rel, string content, bool changed)
    {
        sandbox.Write(rel, content);
        var hash = Sandbox.HashText(content);
        if (changed)
        {
            sandbox.Write(rel, content + "edited\n");
        }
        sandbox.WriteState((rel, hash));
    }

    static string ConflictingState(Sandbox sandbox)
    {
        var path = sandbox.Abs(Fx.CLAUDE_SKILL).Replace("\\", "\\\\", StringComparison.Ordinal);
        return "{\"Version\":1,\"Files\":{\"" + path + "\":\"" + new string('a', 64) + "\",\"" + path.ToUpperInvariant() + "\":\"" + new string('b', 64) + "\"}}";
    }

    static string CaseDuplicateState(Sandbox sandbox)
    {
        var path = sandbox.Abs(Fx.CLAUDE_SKILL).Replace("\\", "\\\\", StringComparison.Ordinal);
        return "{\"Version\":1,\"Files\":{\"" + path + "\":\"" + new string('a', 64) + "\",\"" + path.ToUpperInvariant() + "\":\"" + new string('a', 64) + "\"}}";
    }
}
