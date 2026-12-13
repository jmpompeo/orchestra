using Orchestrate.Shared.Assets;
using static Orchestrate.Tests.WorkflowAssertions;

namespace Orchestrate.Tests;

public class InstallClaudeTests
{
    [Test]
    public async Task Dry_run_creates_nothing()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var before = Directory.GetFiles(sandbox.Home, "*", SearchOption.AllDirectories).Length;

        var dryRun = await sandbox.RunAsync("install", "--tools", "claude", "--dry-run");

        await Check.That(dryRun.ExitCode == 0, "dry run succeeds");
        await Check.That(Directory.GetFiles(sandbox.Home, "*", SearchOption.AllDirectories).Length == before, "dry run does not create Claude files");
        await Assert.That(dryRun.Stdout).Matches(@"Install complete: \d+ file change\(s\) planned\.\r?\n$");
        await Check.That(!File.Exists(sandbox.StatePath) || !File.ReadAllText(sandbox.StatePath).Contains(".claude", StringComparison.Ordinal), "dry run does not record ownership");
    }

    [Test]
    public async Task Claude_install_writes_rendered_agents_instructions_and_skills()
    {
        using var sandbox = Sandbox.Create();
        var assets = new AssetStore();
        var policy = WorkflowPolicy();

        var install = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(install.ExitCode == 0, "Claude install succeeds in isolated home");
        var claudeAgents = Directory.GetFiles(sandbox.HomeFile(".claude", "agents"), "*.md");
        await Check.That(claudeAgents.Length == 4 && claudeAgents.All(path => !File.ReadAllText(path).Contains("@@", StringComparison.Ordinal)), "Claude agent models are rendered");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".claude", "agents", "workflow-explorer.md")).Contains("model: \"claude-haiku-5-5\"", StringComparison.Ordinal), "Claude explorer uses its configured model");
        await RenderedPolicy(File.ReadAllText(sandbox.HomeFile(".claude", "CLAUDE.md")), policy, "installed Claude instructions");
        await Check.That(Flatten(File.ReadAllText(sandbox.HomeFile(".claude", "CLAUDE.md"))).Contains("Run an independent read-only reviewer or refactor audit only when opted in", StringComparison.Ordinal), "installed Claude instructions require review opt-in");
        await Check.That(File.Exists(sandbox.HomeFile(".claude", "skills", "agentic-debugging", "SKILL.md")), "Claude agentic-debugging skill installed");
        await DebugReviewRouting(File.ReadAllText(sandbox.HomeFile(".claude", "skills", "agentic-debugging", "SKILL.md")), "installed Claude debugging skill");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".claude", "skills", "prep", "SKILL.md")).Contains("dashboard.html", StringComparison.Ordinal), "Claude prep skill installs with dashboard handoff");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".claude", "skills", "kickoff", "SKILL.md")).Contains("progress.md", StringComparison.Ordinal), "Claude kickoff skill installs with progress ledger");
        await FeatureRouting(File.ReadAllText(sandbox.HomeFile(".claude", "skills", "agentic-feature-delivery", "SKILL.md")), "installed Claude feature skill");
        await Check.That(File.Exists(sandbox.HomeFile(".claude", "skills", "refactor-code", "SKILL.md")), "Claude refactor-code skill installed");
        await Check.That(!File.Exists(sandbox.HomeFile(".claude", "skills", "refactor-code", "agents", "openai.yaml")), "Claude excludes refactor-code Codex metadata");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".claude", "CLAUDE.md")) == assets.ReadText("global/claude/CLAUDE.md").Replace("{{WORKFLOW_POLICY}}", policy, StringComparison.Ordinal), "Claude installs complete canonical instructions");
        foreach (var skill in new[] { "agentic-feature-delivery", "agentic-debugging" })
        {
            await Check.That(File.ReadAllText(sandbox.HomeFile(".claude", "skills", skill, "SKILL.md")) == assets.ReadText($"skills/{skill}/SKILL.md"), $"Claude installs complete {skill} guidance");
        }
    }

    [Test]
    public async Task Installing_for_cursor_points_at_the_project_commands()
    {
        using var sandbox = Sandbox.Create();

        var install = await sandbox.RunAsync("install", "--tools", "cursor");

        await Assert.That(install.ExitCode).IsEqualTo(0);
        await Assert.That(install.Stdout).Contains("Cursor has no portable global skills directory. Run 'orchestrate cursor-rules --print' or 'orchestrate init-project --tools cursor --apply'.");
    }

    [Test]
    public async Task Without_tools_and_without_a_terminal_install_names_the_flag()
    {
        using var sandbox = Sandbox.Create();

        var install = await sandbox.RunAsync("install");

        await Assert.That(install.ExitCode).IsEqualTo(2);
        await Assert.That(install.Stderr).IsEqualTo("Error: Automated use requires --tools codex,claude,cursor (or all)." + Environment.NewLine);
        await Assert.That(install.Stdout).IsEmpty();
    }

    [Test]
    public async Task On_a_terminal_install_asks_which_tools()
    {
        using var sandbox = Sandbox.Create();
        using var output = new StringWriter();
        var env = sandbox.Env(terminalInput: "l\n") with { Out = output };

        var install = await new Features.Install.InstallCommand(new Orchestrate.Shared.RunContext(env)).RunAsync(new Features.Install.InstallOptions(null, DryRun: true, Backup: false), CancellationToken.None);

        await Assert.That((int)install).IsEqualTo(0);
        await Assert.That(output.ToString()).StartsWith("Install for [c]odex, c[l]aude, curs[o]r, or [a]ll (comma-separated): ");
        await Assert.That(output.ToString()).Contains(".claude");
        await Check.That(!output.ToString().Contains(".codex", StringComparison.Ordinal), "the answer l selects Claude only");
    }

    [Test]
    public async Task An_unknown_prompt_answer_is_rejected()
    {
        using var sandbox = Sandbox.Create();
        var env = sandbox.Env(terminalInput: "vim\n");

        var error = await Assert.That(() => new Features.Install.InstallCommand(new Orchestrate.Shared.RunContext(env)).RunAsync(new Features.Install.InstallOptions(null, DryRun: true, Backup: false), CancellationToken.None))
            .Throws<Orchestrate.Shared.OrchestrateException>();

        await Assert.That(error!.Message).IsEqualTo("Unknown tool 'vim'. Use codex, claude, cursor, or all.");
    }
}
