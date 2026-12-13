namespace Orchestrate.Parity;

// links, directories where files belong, and other filesystem hazards
public static class SafetyScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        yield return ScenarioBuilder.New("safety/directory-at-skill-file")
            .Seed(sb => sb.Mkdir(Fx.CLAUDE_SKILL))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/directory-at-agent-file")
            .Seed(sb => sb.Mkdir(Fx.CODEX_AGENT))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("safety/junction-parent-of-skills")
            .Seed(sb => sb.Junction("home/.claude/skills", "home/elsewhere"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("safety/junction-parent-of-agents")
            .Seed(sb => sb.Junction("home/.codex/agents", "home/elsewhere"))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("safety/junction-dot-claude")
            .Seed(sb => sb.Junction("home/.claude", "home/elsewhere"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/junction-at-skill-file-position")
            .Seed(sb => sb.Junction(Fx.CLAUDE_SKILL, "home/elsewhere"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/junction-skill-dir-with-backup-flag")
            .Seed(sb => sb.Junction("home/.claude/skills", "home/elsewhere"))
            .Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("safety/file-symlink-at-skill-file")
            .Seed(sb =>
            {
                sb.Write("home/target.txt", "target\n");
                sb.FileSymlink(Fx.CLAUDE_SKILL, "home/target.txt");
            })
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/junction-parent-with-tracked-state")
            .Run(Fx.Install("claude"))
            .Do("swap the skills dir for a junction to a copy", sb =>
            {
                Directory.Move(sb.Abs("home/.claude/skills"), sb.Abs("home/moved-skills"));
                sb.Junction("home/.claude/skills", "home/moved-skills");
            })
            .Run(Fx.Install("claude", "--dry-run"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/uninstall-reports-tracked-file-turned-into-directory")
            .Run(Fx.Install("claude"))
            .Do("replace a tracked file with a directory", sb =>
            {
                sb.Delete(Fx.CLAUDE_SKILL);
                sb.Mkdir(Fx.CLAUDE_SKILL);
            })
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/home-is-missing")
            .Seed(sb => sb.Delete("home"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("safety/file-blocks-dot-claude")
            .Seed(sb => sb.Write("home/.claude", "i am a file"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("safety/file-blocks-skills-dir")
            .Seed(sb => sb.Write("home/.claude/skills", "i am a file"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("safety/uninstall-skips-block-behind-linked-parent")
            .Seed(sb =>
            {
                sb.Write("home/elsewhere/CLAUDE.md", "mine\n\n" + Fx.LEGACY_BLOCK + "\n");
                sb.Junction("home/.claude", "home/elsewhere");
            })
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("safety/case-insensitive-existing-name")
            .Seed(sb => sb.Write("home/.claude/skills/agentic-debugging/skill.md", "lowercase twin\n"))
            .Run(Fx.Install("claude"));
    }
}
