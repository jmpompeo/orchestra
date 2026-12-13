namespace Orchestrate.Parity;

public static class ProjectScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        var combos = new[] { "codex", "claude", "cursor", "all", "codex,claude", "claude,cursor", "codex,cursor" };
        foreach (var tools in combos)
        {
            var name = tools.Replace(',', '-');
            yield return ScenarioBuilder.New("init-project/preview-" + name).Run("init-project", "--tools", tools);
            yield return ScenarioBuilder.New("init-project/apply-" + name).Run("init-project", "--tools", tools, "--apply");
        }
        yield return ScenarioBuilder.New("init-project/apply-twice-unchanged-all")
            .Run("init-project", "--tools", "all", "--apply")
            .Run("init-project", "--tools", "all", "--apply");
        yield return ScenarioBuilder.New("init-project/preview-after-apply-shows-conflicts")
            .Run("init-project", "--tools", "claude", "--apply")
            .Run("init-project", "--tools", "claude");
        yield return ScenarioBuilder.New("init-project/apply-recreates-only-the-missing-file")
            .Run("init-project", "--tools", "all", "--apply")
            .Do("delete one generated file", sb => sb.Delete("project/.cursor/commands/prep.md"))
            .Run("init-project", "--tools", "all", "--apply");
        yield return ScenarioBuilder.New("init-project/apply-keeps-existing-user-files")
            .Seed(sb =>
            {
                sb.Write("project/AGENTS.md", "my project rules\n");
                sb.Write("project/docs/agent-context.md", "my context\n");
            })
            .Run("init-project", "--tools", "codex,claude", "--apply");
        yield return ScenarioBuilder.New("init-project/preview-lists-existing-as-conflict")
            .Seed(sb =>
            {
                sb.Write("project/AGENTS.md", "my project rules\n");
                sb.Write("project/docs/agent-context.md", "my context\n");
            })
            .Run("init-project", "--tools", "codex");
        yield return ScenarioBuilder.New("init-project/directory-at-destination")
            .Seed(sb => sb.Mkdir("project/AGENTS.md"))
            .Run("init-project", "--tools", "codex")
            .Run("init-project", "--tools", "codex", "--apply");
        yield return ScenarioBuilder.New("init-project/junction-parent")
            .Seed(sb => sb.Junction("project/docs", "project-elsewhere"))
            .Run("init-project", "--tools", "claude", "--apply");
        yield return ScenarioBuilder.New("init-project/file-blocks-docs-dir")
            .Seed(sb => sb.Write("project/docs", "i am a file"))
            .Run("init-project", "--tools", "claude", "--apply");
        yield return ScenarioBuilder.New("init-project/dry-run-flag-is-ignored-by-apply").Expect(Deltas.STRICT_FLAGS)
            .Run("init-project", "--tools", "claude", "--apply", "--dry-run");
        yield return ScenarioBuilder.New("init-project/dry-run-flag-with-preview").Expect(Deltas.STRICT_FLAGS)
            .Run("init-project", "--tools", "claude", "--dry-run");
        yield return ScenarioBuilder.New("init-project/backup-flag-is-ignored").Expect(Deltas.STRICT_FLAGS)
            .Seed(sb => sb.Write("project/CLAUDE.md", "mine\n"))
            .Run("init-project", "--tools", "claude", "--apply", "--backup");
        yield return ScenarioBuilder.New("init-project/never-writes-state-or-home")
            .Run("init-project", "--tools", "all", "--apply")
            .Run("status");
        yield return ScenarioBuilder.New("init-project/matching-content-reports-unchanged")
            .Run("init-project", "--tools", "cursor", "--apply")
            .Do("a stray extra file in the project", sb => sb.Write("project/notes.txt", "x"))
            .Run("init-project", "--tools", "cursor", "--apply");
        yield return ScenarioBuilder.New("init-project/bad-tool")
            .Run("init-project", "--tools", "bogus", "--apply");
        yield return ScenarioBuilder.New("init-project/print-flag-is-ignored").Expect(Deltas.STRICT_FLAGS)
            .Run("init-project", "--tools", "claude", "--print");
        yield return ScenarioBuilder.New("init-project/user-modified-generated-file-conflicts-on-rerun")
            .Run("init-project", "--tools", "cursor", "--apply")
            .Do("user edits a generated command", sb => sb.Append("project/.cursor/commands/prep.md", "\nmine\n"))
            .Run("init-project", "--tools", "cursor", "--apply");
    }
}
