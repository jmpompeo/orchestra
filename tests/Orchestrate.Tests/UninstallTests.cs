using Orchestrate.Shared.Managed;

namespace Orchestrate.Tests;

public class UninstallTests
{
    [Test]
    public async Task Uninstall_removes_the_unchanged_owned_file()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");

        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "codex");

        await Check.That(uninstall.ExitCode == 0, "uninstall succeeds");
        await Check.That(!File.Exists(sandbox.HomeFile(".codex", "AGENTS.md")), "uninstall removes unchanged owned file");
        await Assert.That(uninstall.Stdout).Contains("Project files were not touched.");
    }

    [Test]
    public async Task Uninstall_keeps_a_file_the_user_changed()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var skill = sandbox.HomeFile(".agents", "skills", "prep", "SKILL.md");
        File.AppendAllText(skill, "\nmine\n");

        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "codex");

        await Assert.That(uninstall.Stdout).Contains($"PRESERVE {Path.GetFullPath(skill)}: changed since Orchestra installed it.");
        await Check.That(File.Exists(skill), "a changed file is kept");
    }

    [Test]
    public async Task Uninstall_dry_run_removes_nothing()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");

        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "codex", "--dry-run");

        await Check.That(File.Exists(sandbox.HomeFile(".codex", "AGENTS.md")), "dry run keeps the file");
        await Assert.That(uninstall.Stdout).Contains("unchanged CLI-owned file(s) would be removed.");
    }

    [Test]
    public async Task Uninstall_needs_tools_and_refuses_cursor()
    {
        using var sandbox = Sandbox.Create();

        var none = await sandbox.RunAsync("uninstall");
        var cursor = await sandbox.RunAsync("uninstall", "--tools", "cursor");

        await Assert.That(none.ExitCode).IsEqualTo(2);
        await Assert.That(none.Stderr).IsEqualTo("Error: uninstall requires --tools codex,claude." + Environment.NewLine);
        await Assert.That(cursor.ExitCode).IsEqualTo(2);
        await Assert.That(cursor.Stderr).IsEqualTo("Error: Cursor has no global installation to uninstall. Project files are never removed automatically." + Environment.NewLine);
    }

    [Test]
    public async Task A_legacy_shaped_install_is_reported_without_taking_ownership()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var rendered = File.ReadAllBytes(sandbox.HomeFile(".codex", "AGENTS.md"));
        using var legacy = Sandbox.Create();
        var instructions = legacy.HomeFile(".codex", "AGENTS.md");
        Directory.CreateDirectory(Path.GetDirectoryName(instructions)!);
        File.WriteAllBytes(instructions, rendered);

        var install = await legacy.RunAsync("install", "--tools", "codex");
        var uninstall = await legacy.RunAsync("uninstall", "--tools", "codex");

        await Check.That(install.ExitCode == 0, "legacy-shaped install is reported without taking ownership");
        await Check.That(uninstall.ExitCode == 0, "legacy-shaped uninstall succeeds");
        await Check.That(File.Exists(instructions), "matching unowned legacy configuration is preserved");
    }

    [Test]
    public async Task Uninstall_preserves_an_owned_file_the_user_edited_to_contain_markers()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "claude");
        var file = sandbox.HomeFile(".claude", "CLAUDE.md");
        File.AppendAllText(file, "\n<!-- orchestra:begin -->\nuser-authored example\n<!-- orchestra:end -->\n");
        var bytes = File.ReadAllBytes(file);

        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");

        await Check.That(uninstall.ExitCode == 0 && File.ReadAllBytes(file).SequenceEqual(bytes), "uninstall preserves modified owned instructions even when they contain markers");
    }

    [Test]
    public async Task Block_markers_are_the_documented_lines()
    {
        await Assert.That(ManagedBlock.BEGIN).IsEqualTo("<!-- orchestra:begin -->");
        await Assert.That(ManagedBlock.END).IsEqualTo("<!-- orchestra:end -->");
    }
}
