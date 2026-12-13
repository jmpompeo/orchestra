using System.Text;
using Orchestrate.Shared.Managed;

namespace Orchestrate.Tests;

// the managed block in a user's own CLAUDE.md, driven through install and uninstall
public class ManagedBlockTests
{
    const string PERSONAL = "# My rules\n\nbe brief\n";

    static string ClaudeFile(Sandbox sandbox)
    {
        var path = sandbox.HomeFile(".claude", "CLAUDE.md");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }

    [Test]
    public async Task Dry_run_does_not_append_to_unowned_instructions()
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        File.WriteAllText(file, PERSONAL);

        var dryRun = await sandbox.RunAsync("install", "--tools", "claude", "--dry-run");

        await Check.That(dryRun.ExitCode == 0 && File.ReadAllText(file) == PERSONAL, "dry run does not append to unowned instructions");
        await Assert.That(dryRun.Stdout).Contains($"APPEND {file} (Orchestra block; your content is kept)");
    }

    [Test]
    public async Task Install_appends_a_block_and_keeps_user_content_without_a_backup()
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        File.WriteAllText(file, PERSONAL);

        var install = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(install.ExitCode == 0, "install into unowned instructions succeeds");
        var merged = File.ReadAllText(file);
        await Check.That(merged.StartsWith(PERSONAL.TrimEnd(), StringComparison.Ordinal) && merged.Contains("Personal engineering workflow", StringComparison.Ordinal), "unowned instructions keep user content and gain the Orchestra block");
        await Check.That(Directory.GetFiles(Path.GetDirectoryName(file)!, "CLAUDE.md.backup.*").Length == 0, "append makes no backup");
        var again = await sandbox.RunAsync("install", "--tools", "claude");
        await Check.That(again.ExitCode == 0 && File.ReadAllText(file) == merged, "repeat install leaves the appended block unchanged");
    }

    [Test]
    public async Task Install_refreshes_a_stale_block_and_uninstall_removes_only_the_block()
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        File.WriteAllText(file, PERSONAL);
        await sandbox.RunAsync("install", "--tools", "claude");
        var merged = File.ReadAllText(file);
        File.WriteAllText(file, merged.Replace("be brief", "be very brief").Replace("Personal engineering workflow", "Stale workflow"));

        var refresh = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(refresh.ExitCode == 0, "install refreshes a stale block");
        var refreshed = File.ReadAllText(file);
        await Check.That(refreshed.Contains("be very brief", StringComparison.Ordinal) && refreshed.Contains("Personal engineering workflow", StringComparison.Ordinal) && !refreshed.Contains("Stale workflow", StringComparison.Ordinal), "refresh rewrites only the block");
        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");
        await Check.That(uninstall.ExitCode == 0, "uninstall succeeds with an appended block");
        await Check.That(File.ReadAllText(file) == "# My rules\n\nbe very brief\n", "uninstall removes only the Orchestra block");
    }

    [Test]
    public async Task Unmatched_markers_are_left_alone()
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        var unmatched = PERSONAL + "<!-- orchestra:begin -->\nno end marker\n";
        File.WriteAllText(file, unmatched);

        var install = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(install.ExitCode == 0 && File.ReadAllText(file) == unmatched, "unmatched markers are left alone");
        await Assert.That(install.Stdout).Contains("unmatched Orchestra block markers; fix or remove them, then re-run.");
    }

    [Test]
    public async Task Inline_marker_mentions_are_user_text_not_a_block()
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        var inline = "# Notes\n\nOrchestra wraps its policy in `<!-- orchestra:begin -->` and `<!-- orchestra:end -->` lines.\n\nkeep this\n";
        File.WriteAllText(file, inline);

        var install = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(install.ExitCode == 0 && File.ReadAllText(file).StartsWith(inline.TrimEnd(), StringComparison.Ordinal) && File.ReadAllText(file).Contains("Personal engineering workflow", StringComparison.Ordinal), "inline marker mentions are user text, not a block");
        File.AppendAllText(file, "    indented after block\n");
        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");
        await Check.That(uninstall.ExitCode == 0 && File.ReadAllText(file) == inline + "    indented after block\n", "uninstall keeps user text before and after the block verbatim");
    }

    [Test]
    public async Task A_legacy_block_is_refreshed_and_removed_with_its_whitespace_intact()
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        File.WriteAllText(file, "personal\r\n\r\n\r\n<!-- orchestra:begin -->\r\nstale\r\n<!-- orchestra:end -->\r\n    suffix\r\n");

        var install = await sandbox.RunAsync("install", "--tools", "claude");
        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");

        await Check.That(install.ExitCode == 0 && uninstall.ExitCode == 0
            && File.ReadAllText(file) == "personal\r\n\r\n\r\n    suffix\r\n", "legacy block refresh and removal preserve surrounding whitespace conservatively");
    }

    [Test]
    [Arguments(new byte[] { 0x23, 0x20, 0xe9 })]
    [Arguments(new byte[] { 0xff, 0xfe, 0x23, 0x00 })]
    public async Task Invalid_encodings_are_never_rewritten(byte[] invalid)
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        File.WriteAllBytes(file, invalid);

        var rejected = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(rejected.ExitCode == 0 && rejected.Stdout.Contains("not valid UTF-8", StringComparison.Ordinal)
            && File.ReadAllBytes(file).SequenceEqual(invalid), "install rejects invalid encodings without changing bytes");
        var invalidBlock = Encoding.UTF8.GetBytes("<!-- orchestra:begin -->\npolicy\n<!-- orchestra:end -->\n").Concat(invalid).ToArray();
        File.WriteAllBytes(file, invalidBlock);
        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");
        await Check.That(uninstall.ExitCode == 0 && File.ReadAllBytes(file).SequenceEqual(invalidBlock), "uninstall preserves invalidly encoded user text around a block");
    }

    [Test]
    [Arguments("rules", false)]
    [Arguments("rules", true)]
    [Arguments("rules\n", false)]
    [Arguments("rules\n", true)]
    [Arguments("rules\n\n\n", false)]
    [Arguments("rules\n\n\n", true)]
    [Arguments("rules\r\n\r\n", false)]
    [Arguments("rules\r\n\r\n", true)]
    [Arguments(" \t\r\n\r\n", false)]
    [Arguments(" \t\r\n\r\n", true)]
    [Arguments("", false)]
    [Arguments("", true)]
    public async Task Whitespace_and_bom_round_trip_to_the_exact_original_bytes(string personalText, bool bom)
    {
        using var sandbox = Sandbox.Create();
        var file = ClaudeFile(sandbox);
        var originalBytes = ManagedInstructionFile.Encode(personalText, bom);
        File.WriteAllBytes(file, originalBytes);

        var install = await sandbox.RunAsync("install", "--tools", "claude");

        await Check.That(install.ExitCode == 0, "install preserves arbitrary original whitespace");
        var installedBytes = File.ReadAllBytes(file);
        await Check.That(installedBytes.AsSpan().StartsWith(originalBytes), "append preserves original bytes including BOM and trailing whitespace");
        var installedText = File.ReadAllText(file);
        File.WriteAllBytes(file, ManagedInstructionFile.Encode(installedText.Replace("Personal engineering workflow", "Stale workflow"), bom));
        var refresh = await sandbox.RunAsync("install", "--tools", "claude");
        await Check.That(refresh.ExitCode == 0 && File.ReadAllBytes(file).SequenceEqual(installedBytes), "block refresh retains separator metadata and original bytes");
        var dryRun = await sandbox.RunAsync("uninstall", "--tools", "claude", "--dry-run");
        await Check.That(dryRun.ExitCode == 0 && File.ReadAllBytes(file).SequenceEqual(installedBytes), "uninstall dry run preserves merged bytes");
        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");
        await Check.That(uninstall.ExitCode == 0, "whitespace round-trip uninstall succeeds");
        await Check.That(File.Exists(file) && File.ReadAllBytes(file).SequenceEqual(originalBytes), "uninstall restores exact original bytes, including an empty user file");
    }

    [Test]
    public async Task Atomic_write_survives_a_failed_stage_and_keeps_permissions()
    {
        using var sandbox = Sandbox.Create();
        Directory.CreateDirectory(sandbox.Root);
        var atomicFile = Path.Combine(sandbox.Root, "atomic-instructions.md");
        var originalAtomic = Encoding.UTF8.GetBytes("personal instructions\n");
        File.WriteAllBytes(atomicFile, originalAtomic);
        var originalMode = OperatingSystem.IsWindows() ? default : File.GetUnixFileMode(atomicFile);

        var failure = await Assert.That(() => ManagedInstructionFile.WriteAtomic(atomicFile, Encoding.UTF8.GetBytes("new instructions"), (stream, bytes) =>
        {
            stream.Write(bytes.AsSpan(0, 3));
            throw new IOException("simulated disk-full staging failure");
        })).Throws<IOException>();

        await Check.That(failure!.Message.Contains("simulated disk-full", StringComparison.Ordinal), "staging failure must propagate");
        await Check.That(File.ReadAllBytes(atomicFile).SequenceEqual(originalAtomic), "partial staging failure preserves the original file");
        await Check.That(Directory.GetFiles(sandbox.Root, ".orchestra-*.tmp").Length == 0, "failed atomic write cleans up its staging file");
        ManagedInstructionFile.WriteAtomic(atomicFile, Encoding.UTF8.GetBytes("new instructions"));
        await Check.That(File.ReadAllText(atomicFile) == "new instructions", "successful atomic write replaces the destination");
        await Check.That(OperatingSystem.IsWindows() || File.GetUnixFileMode(atomicFile) == originalMode, "atomic replacement preserves Unix permissions");
    }

    [Test]
    public async Task Case_insensitive_ownership_updates_the_full_file_and_rejects_conflicting_aliases()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip.Test("path aliases that differ only by case exist on Windows");
        }

        using var sandbox = Sandbox.Create();
        var caseHome = Path.Combine(sandbox.Root, "CaseHome");
        var caseState = Path.Combine(sandbox.Root, "case-state");
        var upper = new Dictionary<string, string> { ["AGENT_HARNESS_HOME"] = caseHome.ToUpperInvariant(), ["AGENT_HARNESS_STATE_HOME"] = caseState };
        var lower = new Dictionary<string, string> { ["AGENT_HARNESS_HOME"] = caseHome, ["AGENT_HARNESS_STATE_HOME"] = caseState };
        Task<Captured> RunWith(Dictionary<string, string> variables) => InProcess.RunAsync(sandbox.Env(extra: variables), "install", "--tools", "claude");

        await RunWith(lower);
        var caseFile = Path.Combine(caseHome, ".claude", "CLAUDE.md");
        File.WriteAllText(caseFile, "old owned policy");
        var caseStatePath = Path.Combine(caseState, "state.json");
        var caseDocument = System.Text.Json.JsonSerializer.Deserialize<Orchestrate.Shared.Ownership.StateDocument>(File.ReadAllText(caseStatePath))!;
        caseDocument.Files[caseFile] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(caseFile))).ToLowerInvariant();
        caseDocument.Files[caseFile.ToUpperInvariant()] = caseDocument.Files[caseFile];
        File.WriteAllText(caseStatePath, System.Text.Json.JsonSerializer.Serialize(caseDocument));

        var update = await RunWith(upper);

        await Check.That(update.ExitCode == 0 && !File.ReadAllText(caseFile).Contains("old owned policy", StringComparison.Ordinal)
            && !File.ReadAllText(caseFile).Contains(ManagedBlock.BEGIN, StringComparison.Ordinal), "case-insensitive ownership updates the full file instead of appending");
        File.AppendAllText(caseFile, "\nuser edit");
        var editedCaseBytes = File.ReadAllBytes(caseFile);
        var preserved = await RunWith(upper);
        await Check.That(preserved.ExitCode == 0 && File.ReadAllBytes(caseFile).SequenceEqual(editedCaseBytes), "case-insensitive ownership preserves modified owned files");
        var conflictingDocument = System.Text.Json.JsonSerializer.Deserialize<Orchestrate.Shared.Ownership.StateDocument>(File.ReadAllText(caseStatePath))!;
        conflictingDocument.Files[caseFile.ToUpperInvariant()] = "conflicting-hash";
        File.WriteAllText(caseStatePath, System.Text.Json.JsonSerializer.Serialize(conflictingDocument));
        var ambiguous = await RunWith(upper);
        await Check.That(ambiguous.ExitCode == 2 && ambiguous.Stderr.Contains("conflicting ownership records", StringComparison.Ordinal)
            && File.ReadAllBytes(caseFile).SequenceEqual(editedCaseBytes), "conflicting case aliases are rejected before changing configuration");
    }
}
