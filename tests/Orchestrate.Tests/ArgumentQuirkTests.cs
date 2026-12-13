namespace Orchestrate.Tests;

// kept from the previous release on purpose: scripts and installers depend on these exact messages and exit codes
public class ArgumentQuirkTests
{
    static string Err(string message) => $"Error: {message}" + Environment.NewLine;

    [Test]
    [Arguments(new[] { "frobnicate" }, "Unknown command 'frobnicate'. Run orchestrate --help.")]
    [Arguments(new[] { "FROB" }, "Unknown command 'frob'. Run orchestrate --help.")]
    [Arguments(new[] { "" }, "Unknown command ''. Run orchestrate --help.")]
    [Arguments(new[] { "HELP" }, "Unknown command 'help'. Run orchestrate --help.")]
    [Arguments(new[] { "-v" }, "Unknown command '-v'. Run orchestrate --help.")]
    [Arguments(new[] { "--version", "--dry-run" }, "Unknown command '--version'. Run orchestrate --help.")]
    [Arguments(new[] { "--version", "extra" }, "Unknown option 'extra'.")]
    [Arguments(new[] { "frobnicate", "--bad" }, "Unknown option '--bad'.")]
    [Arguments(new[] { "--tools", "x" }, "Unknown option 'x'.")]
    [Arguments(new[] { "install", "--bogus" }, "Unknown option '--bogus'.")]
    [Arguments(new[] { "install", "extra" }, "Unknown option 'extra'.")]
    [Arguments(new[] { "install", "-t", "codex" }, "Unknown option '-t'.")]
    [Arguments(new[] { "status", "--json" }, "Unknown option '--json'.")]
    [Arguments(new[] { "install", "--tools" }, "--tools requires a value.")]
    [Arguments(new[] { "install", "--tools", "bogus" }, "Unknown tool 'bogus'. Use codex, claude, cursor, or all.")]
    [Arguments(new[] { "install", "--tools=" }, "At least one tool is required.")]
    [Arguments(new[] { "install", "--tools", "" }, "At least one tool is required.")]
    [Arguments(new[] { "install", "--tools", "--dry-run" }, "--tools requires a value.")]
    [Arguments(new[] { "install", "--tools", "-x" }, "--tools requires a value.")]
    [Arguments(new[] { "uninstall", "--tools", "--dry-run" }, "--tools requires a value.")]
    [Arguments(new[] { "init-project", "--tools", "--apply" }, "--tools requires a value.")]
    [Arguments(new[] { "install", "--tools=--dry-run" }, "Unknown tool '--dry-run'. Use codex, claude, cursor, or all.")]
    [Arguments(new[] { "init-project", "--tools", "nope" }, "Unknown tool 'nope'. Use codex, claude, cursor, or all.")]
    public async Task A_rejected_command_line_prints_one_error_line_and_exits_2(string[] args, string message)
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync(args);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo(Err(message));
        await Assert.That(run.Stdout).IsEmpty();
    }

    [Test]
    public async Task Flags_are_checked_before_the_command_name()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("frobnicate", "--tools");

        await Assert.That(run.Stderr).IsEqualTo(Err("--tools requires a value."));
    }

    [Test]
    public async Task Command_names_are_case_insensitive()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("DOCTOR");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).StartsWith($"Home: {sandbox.Home}");
    }

    [Test]
    public async Task Every_config_command_accepts_every_config_flag()
    {
        using var sandbox = Sandbox.Create();

        var status = await sandbox.RunAsync("status", "--tools", "zzz", "--dry-run", "--backup", "--apply", "--print");
        var doctor = await sandbox.RunAsync("doctor", "--tools=zzz", "--dry-run");

        await Assert.That(status.ExitCode).IsEqualTo(0);
        await Assert.That(doctor.ExitCode).IsEqualTo(0);
    }

    [Test]
    public async Task Tools_takes_the_next_argument_and_the_last_one_wins()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("install", "--tools", "claude", "--tools=codex", "--dry-run");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).Contains(".codex");
        await Assert.That(run.Stdout).DoesNotContain(".claude");
    }

    [Test]
    public async Task Doctor_prints_the_paths_and_bundled_skills()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("doctor");

        await Check.That(run.ExitCode == 0 && run.Stdout.Contains("anonymous HTTPS", StringComparison.Ordinal) && !run.Stdout.Contains("authenticated", StringComparison.Ordinal), "doctor reports credential-free updates");
        await Assert.That(run.Stdout).Contains($"State: {sandbox.StatePath}");
        await Assert.That(run.Stdout).Contains("Bundled skills: ");
    }

    [Test]
    public async Task Status_counts_tracked_files_per_tool()
    {
        using var sandbox = Sandbox.Create();
        await sandbox.RunAsync("install", "--tools", "claude");

        var status = await sandbox.RunAsync("status");

        await Assert.That(status.Stdout).Contains($"State file: {sandbox.StatePath}");
        await Assert.That(status.Stdout).Contains($"Codex: 0 CLI-owned file(s) tracked at {sandbox.HomeFile(".codex")}");
        await Assert.That(status.Stdout).Matches(@"Claude: [1-9]\d* CLI-owned file\(s\) tracked at ");
        await Assert.That(status.Stdout).EndsWith("Cursor: project-local only; run init-project in each project." + Environment.NewLine);
    }

    [Test]
    public async Task Update_dry_run_ignores_the_other_flags()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("update", "--tools", "x", "--dry-run");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).StartsWith("DRY-RUN: would anonymously download the latest stable public release for ");
    }
}
