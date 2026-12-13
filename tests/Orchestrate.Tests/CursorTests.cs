using Orchestrate.Features.InitProject;
using Orchestrate.Shared.Assets;
using static Orchestrate.Tests.WorkflowAssertions;

namespace Orchestrate.Tests;

public class CursorTests
{
    [Test]
    public async Task Cursor_rules_print_the_complete_canonical_rules_body()
    {
        using var sandbox = Sandbox.Create();
        var assets = new AssetStore();
        var policy = WorkflowPolicy();

        var cursorRules = await sandbox.RunAsync("cursor-rules", "--print");

        var canonicalRules = assets.ReadText("global/cursor/USER_RULES.md").Replace("{{WORKFLOW_POLICY}}", policy, StringComparison.Ordinal).Split("```text\n", StringSplitOptions.None)[1].Split("```", StringSplitOptions.None)[0].Trim();
        await Check.That(cursorRules.ExitCode == 0 && cursorRules.Stdout.Trim() == canonicalRules, "Cursor prints the complete canonical rules body");
        await RenderedPolicy(cursorRules.Stdout, policy, "printed Cursor user rules");
    }

    [Test]
    public async Task Cursor_rules_without_print_is_an_error()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("cursor-rules");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: cursor-rules requires --print." + Environment.NewLine);
    }

    [Test]
    public async Task Project_preview_writes_nothing()
    {
        using var sandbox = Sandbox.Create();

        var preview = await sandbox.RunInProjectAsync("init-project", "--tools", "cursor");

        await Check.That(preview.ExitCode == 0, "project preview succeeds");
        await Check.That(!Directory.Exists(sandbox.ProjectFile(".cursor")), "project preview does not write");
        await Assert.That(preview.Stdout).StartsWith("Preview only. Re-run with --apply to create missing files.");
        await Assert.That(preview.Stdout).Contains($"CREATE {sandbox.ProjectFile(".cursor", "commands", "prep.md")}");
    }

    [Test]
    public async Task Cursor_project_apply_generates_rules_commands_and_runners()
    {
        using var sandbox = Sandbox.Create();
        var assets = new AssetStore();
        var policy = WorkflowPolicy();

        var apply = await sandbox.RunInProjectAsync("init-project", "--tools", "cursor", "--apply");

        await Check.That(apply.ExitCode == 0, "Cursor project apply succeeds");
        var cursorProjectRule = sandbox.ProjectFile(".cursor", "rules", "agentic-feature-workflow.mdc");
        await RenderedPolicy(File.ReadAllText(cursorProjectRule), policy, "generated Cursor project rule");
        await Check.That(Flatten(File.ReadAllText(cursorProjectRule)).Contains("Run model reviews only when opted in", StringComparison.Ordinal), "generated Cursor project rule requires review opt-in");
        await Check.That(File.Exists(sandbox.ProjectFile(".cursor", "commands", "agentic-feature-delivery.md")), "Cursor command generated");
        await Check.That(File.Exists(sandbox.ProjectFile(".cursor", "orchestra", "validate.mjs")), "Cursor receives the portable validation runner");
        var feature = File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", "agentic-feature-delivery.md"));
        await Check.That(feature.Contains("`.cursor/orchestra/validate.mjs`", StringComparison.Ordinal), "Cursor validation instructions resolve to installed runner");
        await FeatureRouting(feature, "generated Cursor feature command");
        await Check.That(feature.Contains("shared Git branch", StringComparison.Ordinal), "Cursor feature command refers to the shared Git gate");
        await Check.That(feature.Contains("reviewable draft or diff", StringComparison.Ordinal), "Cursor feature command retains refactor audit sequencing");
        await Check.That(File.Exists(sandbox.ProjectFile(".cursor", "commands", "agentic-debugging.md")), "Cursor agentic-debugging command generated");
        var debugging = File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", "agentic-debugging.md"));
        await Check.That(debugging.Contains("compact evidence ledger", StringComparison.Ordinal), "Cursor agentic-debugging command retains workflow body");
        foreach (var skill in new[] { "agentic-feature-delivery", "agentic-debugging" })
        {
            await Check.That(File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", skill + ".md")) == CursorCommandGenerator.FromSkill(skill, assets.ReadText($"skills/{skill}/SKILL.md")), $"Cursor generates complete {skill} guidance from its canonical skill");
        }
        await DebugReviewRouting(debugging, "generated Cursor debugging command");
        await Check.That(File.Exists(sandbox.ProjectFile(".cursor", "commands", "grill-me.md")), "Cursor grill-me command generated");
        await Check.That(File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", "prep.md")).Contains("heartbeat.js", StringComparison.Ordinal), "Cursor prep command includes heartbeat dashboard contract");
        await Check.That(File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", "kickoff.md")).Contains("orchestrate heartbeat event", StringComparison.Ordinal), "Cursor kickoff command includes task events");
        await Check.That(File.ReadAllText(sandbox.ProjectFile(".cursor", "orchestra", "cursor-sdk-run.mjs")).Contains("cursor-sdk", StringComparison.Ordinal), "Cursor measured-run launcher installs with project commands");
        await Check.That(File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", "grill-me.md")).Contains("Return automatically to the originating workflow", StringComparison.Ordinal), "Cursor grill-me command returns to the originating workflow");
        await Check.That(File.Exists(sandbox.ProjectFile(".cursor", "commands", "refactor-code.md")), "Cursor refactor-code command generated");
        await Check.That(File.ReadAllText(sandbox.ProjectFile(".cursor", "commands", "refactor-code.md")).Contains("explicit writable-file allowlist", StringComparison.Ordinal), "Cursor refactor-code command retains scope gate");
    }

    [Test]
    public async Task Repeat_apply_preserves_files_the_user_modified()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunInProjectAsync("init-project", "--tools", "cursor", "--apply");
        var rule = sandbox.ProjectFile(".cursor", "rules", "agentic-feature-workflow.mdc");
        var command = sandbox.ProjectFile(".cursor", "commands", "agentic-feature-delivery.md");
        File.AppendAllText(rule, "\nUser project rule\n");
        File.AppendAllText(command, "\nUser command edit\n");

        var again = await sandbox.RunInProjectAsync("init-project", "--tools", "cursor", "--apply");

        await Check.That(again.ExitCode == 0, "repeat Cursor project apply handles existing files");
        await Check.That(File.ReadAllText(rule).EndsWith("\nUser project rule\n", StringComparison.Ordinal), "repeat apply preserves modified Cursor project rule");
        await Check.That(File.ReadAllText(command).EndsWith("\nUser command edit\n", StringComparison.Ordinal), "repeat apply preserves modified Cursor command");
        await Assert.That(again.Stdout).Contains($"CONFLICT {rule}: exists; merge manually, then keep your version.");
    }

    [Test]
    public async Task Init_project_for_codex_and_claude_creates_the_agent_files()
    {
        using var sandbox = Sandbox.Create();

        var apply = await sandbox.RunInProjectAsync("init-project", "--tools", "codex,claude", "--apply");

        await Assert.That(apply.ExitCode).IsEqualTo(0);
        await Check.That(File.Exists(sandbox.ProjectFile("AGENTS.md")) && File.Exists(sandbox.ProjectFile("CLAUDE.md")), "project gets both instruction files");
        await Check.That(File.Exists(sandbox.ProjectFile("docs", "agent-context.md")), "project gets the shared docs");
        await Check.That(!Directory.Exists(sandbox.ProjectFile(".cursor")), "no cursor files unless asked");
        await Assert.That(apply.Stdout).Contains("Project initialization complete: 5 file(s) created.");
    }
}
