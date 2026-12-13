using System.Security.Cryptography;
using System.Text.Json;
using Orchestrate.Shared.Assets;
using Orchestrate.Shared.Ownership;
using static Orchestrate.Tests.WorkflowAssertions;

namespace Orchestrate.Tests;

public class InstallCodexTests
{
    [Test]
    public async Task Codex_install_writes_rendered_agents_instructions_and_skills()
    {
        using var sandbox = Sandbox.Create();
        var assets = new AssetStore();
        var policy = WorkflowPolicy();

        var install = await sandbox.RunAsync("install", "--tools", "codex");

        await Check.That(install.ExitCode == 0, "Codex install succeeds in isolated home");
        await Check.That(File.Exists(sandbox.HomeFile(".codex", "AGENTS.md")), "Codex instructions installed");
        var codexAgents = Directory.GetFiles(sandbox.HomeFile(".codex", "agents"), "*.toml");
        await Check.That(codexAgents.Length == 4 && codexAgents.All(path => !File.ReadAllText(path).Contains("@@", StringComparison.Ordinal)), "Codex agent models are rendered");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".codex", "agents", "workflow_explorer.toml")).Contains("model = \"gpt-6-luna\"", StringComparison.Ordinal), "Codex explorer uses its configured model");
        await RenderedPolicy(File.ReadAllText(sandbox.HomeFile(".codex", "AGENTS.md")), policy, "installed Codex instructions");
        await Check.That(Flatten(File.ReadAllText(sandbox.HomeFile(".codex", "AGENTS.md"))).Contains("Run an independent read-only reviewer or refactor audit only when opted in", StringComparison.Ordinal), "installed Codex instructions require review opt-in");
        await Check.That(File.Exists(sandbox.HomeFile(".agents", "skills", "agentic-feature-delivery", "SKILL.md")), "Codex skill installed");
        await FeatureRouting(File.ReadAllText(sandbox.HomeFile(".agents", "skills", "agentic-feature-delivery", "SKILL.md")), "installed Codex feature skill");
        await Check.That(File.Exists(sandbox.HomeFile(".agents", "skills", "agentic-debugging", "SKILL.md")), "agentic-debugging skill installed");
        await DebugReviewRouting(File.ReadAllText(sandbox.HomeFile(".agents", "skills", "agentic-debugging", "SKILL.md")), "installed Codex debugging skill");
        await Check.That(File.Exists(sandbox.HomeFile(".agents", "skills", "grill-me", "SKILL.md")), "grill-me skill installed");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".agents", "skills", "prep", "SKILL.md")).Contains("orchestrate heartbeat init", StringComparison.Ordinal), "Codex prep skill installs with heartbeat setup");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".agents", "skills", "prep", "scripts", "codex-app-server-run.mjs")).Contains("thread/tokenUsage/updated", StringComparison.Ordinal), "Codex measured app-server launcher installs with prep");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".agents", "skills", "kickoff", "SKILL.md")).Contains("orchestrate heartbeat event", StringComparison.Ordinal), "Codex kickoff skill installs with event writes");
        await Check.That(File.Exists(sandbox.HomeFile(".agents", "skills", "refactor-code", "SKILL.md")), "refactor-code skill installed");
        await Check.That(File.Exists(sandbox.HomeFile(".agents", "skills", "refactor-code", "agents", "openai.yaml")), "refactor-code Codex metadata installed");
        await Check.That(File.ReadAllText(sandbox.HomeFile(".codex", "AGENTS.md")) == assets.ReadText("global/codex/AGENTS.md").Replace("{{WORKFLOW_POLICY}}", policy, StringComparison.Ordinal), "Codex installs complete canonical instructions");
        foreach (var skill in new[] { "agentic-feature-delivery", "agentic-debugging" })
        {
            await Check.That(File.ReadAllText(sandbox.HomeFile(".agents", "skills", skill, "SKILL.md")) == assets.ReadText($"skills/{skill}/SKILL.md"), $"Codex installs complete {skill} guidance");
        }
    }

    [Test]
    public async Task Repeat_install_is_a_no_op()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var before = File.ReadAllBytes(sandbox.HomeFile(".codex", "AGENTS.md"));

        var again = await sandbox.RunAsync("install", "--tools", "codex");

        await Check.That(again.ExitCode == 0, "repeat install is a no-op");
        await Assert.That(again.Stdout).EndsWith("Install complete: 0 file change(s)." + Environment.NewLine);
        await Check.That(File.ReadAllBytes(sandbox.HomeFile(".codex", "AGENTS.md")).SequenceEqual(before), "repeat install leaves files unchanged");
    }

    [Test]
    public async Task A_modified_file_is_a_conflict_and_backup_replaces_it()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var instructions = sandbox.HomeFile(".codex", "AGENTS.md");
        File.WriteAllText(instructions, "personal change");

        var conflict = await sandbox.RunAsync("install", "--tools", "codex");

        await Check.That(conflict.ExitCode == 0, "modified file conflict is non-destructive");
        await Check.That(File.ReadAllText(instructions) == "personal change", "conflict preserves user configuration");

        var backup = await sandbox.RunAsync("install", "--tools", "codex", "--backup");

        await Check.That(backup.ExitCode == 0, "explicit backup replacement succeeds");
        await Check.That(File.ReadAllText(instructions).Contains("Personal engineering workflow", StringComparison.Ordinal), "backup replacement installs managed content");
        await Check.That(Directory.GetFiles(sandbox.HomeFile(".codex"), "AGENTS.md.backup.*").Length == 1, "backup is retained");
    }

    [Test]
    public async Task A_stale_unchanged_skill_is_reconciled_away()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var stale = sandbox.HomeFile(".agents", "skills", "retired", "SKILL.md");
        Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
        File.WriteAllText(stale, "retired");
        // kept from the previous suite: the state file is written the way the previous release wrote it
        var document = JsonSerializer.Deserialize<StateDocument>(File.ReadAllText(sandbox.StatePath))!;
        document.Files[Path.GetFullPath(stale)] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(stale))).ToLowerInvariant();
        File.WriteAllText(sandbox.StatePath, JsonSerializer.Serialize(document));

        var install = await sandbox.RunAsync("install", "--tools", "codex");

        await Check.That(install.ExitCode == 0 && !File.Exists(stale), "stale unchanged skill is reconciled");
    }

    [Test]
    public async Task A_changed_stale_skill_is_preserved()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var stale = sandbox.HomeFile(".agents", "skills", "retired", "SKILL.md");
        Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
        File.WriteAllText(stale, "retired");
        var document = JsonSerializer.Deserialize<StateDocument>(File.ReadAllText(sandbox.StatePath))!;
        document.Files[Path.GetFullPath(stale)] = "not-the-hash";
        File.WriteAllText(sandbox.StatePath, JsonSerializer.Serialize(document));

        var install = await sandbox.RunAsync("install", "--tools", "codex");

        await Assert.That(install.Stdout).Contains($"PRESERVE stale skill file {Path.GetFullPath(stale)}: changed, missing, or unsafe.");
        await Check.That(File.Exists(stale), "a changed stale skill is left alone");
    }
}
