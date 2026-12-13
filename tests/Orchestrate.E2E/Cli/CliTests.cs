using System.Text.RegularExpressions;
using Orchestrate.E2E.Harness;

namespace Orchestrate.E2E.Cli;

// drives the published native exe, docs/specs/cli.md is the contract
public partial class CliTests
{
    const byte ESCAPE = 0x1b;

    // two spaces, a command name, two or more spaces, a description: the command rows of --help
    [GeneratedRegex(@"^  ([a-z][a-z-]*)\s{2,}\S", RegexOptions.Multiline)]
    private static partial Regex CommandRow();

    [Test]
    public async Task Help_exits_zero_and_lists_the_commands()
    {
        var run = await OrchestrateProcess.RunAsync("--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        foreach (var command in new[] { "install", "uninstall", "status", "doctor", "init-project", "cursor-rules", "update", "models", "heartbeat", "skill", "help" })
        {
            await Assert.That(run.Stdout).Contains($"  {command} ");
        }
    }

    [Test]
    public async Task Help_has_examples_and_the_exit_codes_on_one_screen()
    {
        var run = await OrchestrateProcess.RunAsync("--help");

        await Assert.That(run.Stdout).Contains("Examples:");
        await Assert.That(run.Stdout).Contains("orchestrate install --tools claude --dry-run");
        await Assert.That(run.Stdout).Contains("Exit codes: 0 ok, 2 error or bad usage");
        await Assert.That(run.Stdout).Contains("More: orchestrate help <command>");
        await Assert.That(run.Lines.Length).IsLessThan(45);
        await Assert.That(run.StdoutBytes.Contains(ESCAPE)).IsFalse();
    }

    [Test]
    public async Task Help_for_a_command_is_the_same_both_ways()
    {
        var viaHelp = await OrchestrateProcess.RunAsync("help", "install");
        var direct = await OrchestrateProcess.RunAsync("install", "--help");

        await Assert.That(viaHelp.ExitCode).IsEqualTo(0);
        await Assert.That(viaHelp.Stdout).Contains("--dry-run");
        await Assert.That(viaHelp.Stdout).Contains("--backup");
        await Assert.That(viaHelp.Stdout).IsEqualTo(direct.Stdout);
    }

    [Test]
    public async Task Version_prints_a_version_and_the_runtime_id()
    {
        var run = await OrchestrateProcess.RunAsync("--version");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout.Trim()).Matches(@"^\d+\.\d+\.\d+ \([a-z0-9.-]+\)$");
    }

    [Test]
    public async Task Skill_prints_frontmatter_and_covers_every_command_in_help()
    {
        var skill = await OrchestrateProcess.RunAsync("skill");
        var help = await OrchestrateProcess.RunAsync("--help");

        await Assert.That(skill.ExitCode).IsEqualTo(0);
        await Assert.That(skill.Stdout).StartsWith("---");
        await Assert.That(skill.Stdout).Contains("name: orchestrate");
        await Assert.That(skill.Stdout).Contains("description: Use when");

        var commands = CommandRow().Matches(help.Stdout).Select(match => match.Groups[1].Value).ToArray();
        await Assert.That(commands).Contains("install");
        await Assert.That(commands).Contains("heartbeat");
        foreach (var command in commands)
        {
            await Assert.That(skill.Stdout).Contains($"orchestrate {command}");
        }
    }

    [Test]
    public async Task Unknown_command_is_exit_2_and_names_help()
    {
        var run = await OrchestrateProcess.RunAsync("frobnicate");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stdout).IsEmpty();
        await Assert.That(run.Stderr.TrimEnd()).IsEqualTo("Error: Unknown command 'frobnicate'. Run orchestrate --help.");
    }

    [Test]
    public async Task Unknown_option_is_exit_2()
    {
        var run = await OrchestrateProcess.RunAsync("install", "--bogus");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr.TrimEnd()).IsEqualTo("Error: Unknown option '--bogus'.");
    }

    [Test]
    public async Task Install_without_tools_and_without_a_terminal_names_the_flag()
    {
        using var sandbox = E2eSandbox.Create();

        var run = await sandbox.RunAsync("install");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr.TrimEnd()).IsEqualTo("Error: Automated use requires --tools codex,claude,cursor (or all).");
        await Assert.That(Directory.GetFileSystemEntries(sandbox.Home)).IsEmpty();
    }

    [Test]
    public async Task Install_dry_run_then_install_then_uninstall_round_trips_the_home()
    {
        using var sandbox = E2eSandbox.Create();

        var preview = await sandbox.RunAsync("install", "--tools", "claude", "--dry-run");
        var created = Directory.GetFileSystemEntries(sandbox.Home).Length;
        var install = await sandbox.RunAsync("install", "--tools", "claude");
        var installed = File.Exists(Path.Combine(sandbox.Home, ".claude", "CLAUDE.md"));
        var status = await sandbox.RunAsync("status");
        var uninstall = await sandbox.RunAsync("uninstall", "--tools", "claude");

        await Assert.That(preview.ExitCode).IsEqualTo(0);
        await Assert.That(preview.Stdout).Contains("CREATE ");
        await Assert.That(preview.Lines[^1]).Matches(@"^Install complete: \d+ file change\(s\) planned\.$");
        await Assert.That(created).IsEqualTo(0);
        await Assert.That(install.ExitCode).IsEqualTo(0);
        await Assert.That(installed).IsTrue();
        await Assert.That(status.Stdout).Contains($"State file: {Path.Combine(sandbox.State, "state.json")}");
        await Assert.That(uninstall.ExitCode).IsEqualTo(0);
        await Assert.That(File.Exists(Path.Combine(sandbox.Home, ".claude", "CLAUDE.md"))).IsFalse();
        await Assert.That(uninstall.Lines[^1]).StartsWith("Uninstall complete: ");
    }

    [Test]
    public async Task A_file_the_user_changed_is_a_conflict_and_stays_untouched()
    {
        using var sandbox = E2eSandbox.Create();
        await sandbox.RunAsync("install", "--tools", "codex");
        var instructions = Path.Combine(sandbox.Home, ".codex", "AGENTS.md");
        File.WriteAllText(instructions, "personal change");

        var run = await sandbox.RunAsync("install", "--tools", "codex");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).Contains("CONFLICT ");
        await Assert.That(File.ReadAllText(instructions)).IsEqualTo("personal change");
    }

    [Test]
    public async Task Init_project_previews_then_creates_only_with_apply()
    {
        using var sandbox = E2eSandbox.Create();

        var preview = await sandbox.RunAsync("init-project", "--tools", "claude");
        var existedAfterPreview = File.Exists(Path.Combine(sandbox.Project, "CLAUDE.md"));
        var apply = await sandbox.RunAsync("init-project", "--tools", "claude", "--apply");

        await Assert.That(preview.Lines[0]).IsEqualTo("Preview only. Re-run with --apply to create missing files.");
        await Assert.That(existedAfterPreview).IsFalse();
        await Assert.That(apply.Lines[^1]).Matches(@"^Project initialization complete: \d+ file\(s\) created\.$");
        await Assert.That(File.Exists(Path.Combine(sandbox.Project, "CLAUDE.md"))).IsTrue();
    }

    [Test]
    public async Task Update_dry_run_downloads_nothing()
    {
        var run = await OrchestrateProcess.RunAsync("update", "--dry-run");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).StartsWith("DRY-RUN: would anonymously download the latest stable public release for ");
    }

    [Test]
    public async Task Models_inspect_reports_missing_installs_without_creating_them()
    {
        using var sandbox = E2eSandbox.Create();

        var run = await sandbox.RunAsync("models", "inspect", "--tool", "claude");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).Contains("claude/worker: configured=");
        await Assert.That(run.Stdout).Contains("installed=missing");
        await Assert.That(Directory.GetFileSystemEntries(sandbox.Home)).IsEmpty();
    }

    [Test]
    public async Task Doctor_prints_no_escape_bytes()
    {
        using var sandbox = E2eSandbox.Create();

        var run = await sandbox.RunAsync("doctor");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).Contains($"Home: {sandbox.Home}");
        await Assert.That(run.StdoutBytes.Contains(ESCAPE)).IsFalse();
    }

    const string NON_ASCII = "\u00e9\u65e5\u672c";

    [Test]
    public async Task Redirected_output_is_utf8_without_a_byte_order_mark()
    {
        using var sandbox = E2eSandbox.Create();
        var home = Path.Combine(sandbox.Root, "home-" + NON_ASCII);
        Directory.CreateDirectory(home);
        var options = sandbox.Options with { Env = new Dictionary<string, string>(sandbox.Options.Env!) { ["AGENT_HARNESS_HOME"] = home } };

        var run = await OrchestrateProcess.RunAsync(["doctor"], options);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.StdoutBytes.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF })).IsFalse();
        await Assert.That(run.StdoutBytes.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes($"Home: {home}")) >= 0).IsTrue();
    }

    [Test]
    public async Task Redirected_errors_are_utf8_too()
    {
        using var sandbox = E2eSandbox.Create();
        var state = Path.Combine(sandbox.Root, "state-" + NON_ASCII);
        Directory.CreateDirectory(state);
        await File.WriteAllTextAsync(Path.Combine(state, "state.json"), "{");
        var options = sandbox.Options with { Env = new Dictionary<string, string>(sandbox.Options.Env!) { ["AGENT_HARNESS_STATE_HOME"] = state } };

        var run = await OrchestrateProcess.RunAsync(["status"], options);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).Contains(Path.Combine(state, "state.json"));
        await Assert.That(run.Stderr).DoesNotContain("\uFFFD");
    }

    [Test]
    public async Task An_error_naming_non_ascii_text_is_raw_utf8_on_stderr_with_no_byte_order_mark()
    {
        using var sandbox = E2eSandbox.Create();

        var run = await sandbox.RunAsync("\u00e9\u65e5\u672c");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.StdoutBytes).IsEmpty();
        await Assert.That(run.StderrBytes.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF })).IsFalse();
        var expected = System.Text.Encoding.UTF8.GetBytes($"Error: Unknown command '{NON_ASCII}'. Run orchestrate --help.{Environment.NewLine}");
        await Assert.That(run.StderrBytes).IsEquivalentTo(expected);
    }
}
