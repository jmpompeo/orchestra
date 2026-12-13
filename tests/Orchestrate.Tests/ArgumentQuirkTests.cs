namespace Orchestrate.Tests;

// the exact messages and exit codes scripts and installers see for a bad command line. the eight deliberate changes are in docs/decisions.md
public class ArgumentQuirkTests
{
    static string Err(string message) => $"Error: {message}" + Environment.NewLine;

    [Test]
    [Arguments(new[] { "frobnicate" }, "Unknown command 'frobnicate'. Run orchestrate --help.")]
    [Arguments(new[] { "FROB" }, "Unknown command 'FROB'. Run orchestrate --help.")]
    [Arguments(new[] { "FrobNicate", "--tools" }, "Unknown command 'FrobNicate'. Run orchestrate --help.")]
    [Arguments(new[] { "" }, "Unknown command ''. Run orchestrate --help.")]
    [Arguments(new[] { "HELP" }, "Unknown command 'HELP'. Did you mean 'help'? Run orchestrate --help.")]
    [Arguments(new[] { "-v" }, "Unknown command '-v'. Run orchestrate --help.")]
    [Arguments(new[] { "--version", "--dry-run" }, "Unknown command '--version'. Run orchestrate --help.")]
    [Arguments(new[] { "--version", "extra" }, "Unknown command '--version'. Run orchestrate --help.")]
    [Arguments(new[] { "frobnicate", "--bad" }, "Unknown command 'frobnicate'. Run orchestrate --help.")]
    [Arguments(new[] { "frobnicate", "--tools" }, "Unknown command 'frobnicate'. Run orchestrate --help.")]
    [Arguments(new[] { "frobnicate", "--tools", "--dry-run" }, "Unknown command 'frobnicate'. Run orchestrate --help.")]
    [Arguments(new[] { "--tools", "x" }, "Unknown command '--tools'. Run orchestrate --help.")]
    [Arguments(new[] { "instal" }, "Unknown command 'instal'. Did you mean 'install'? Run orchestrate --help.")]
    [Arguments(new[] { "INSTAL", "--bad" }, "Unknown command 'INSTAL'. Did you mean 'install'? Run orchestrate --help.")]
    [Arguments(new[] { "unistall" }, "Unknown command 'unistall'. Did you mean 'uninstall'? Run orchestrate --help.")]
    [Arguments(new[] { "stats" }, "Unknown command 'stats'. Did you mean 'status'? Run orchestrate --help.")]
    [Arguments(new[] { "doctr" }, "Unknown command 'doctr'. Did you mean 'doctor'? Run orchestrate --help.")]
    [Arguments(new[] { "init-projct" }, "Unknown command 'init-projct'. Did you mean 'init-project'? Run orchestrate --help.")]
    [Arguments(new[] { "cursor-rule" }, "Unknown command 'cursor-rule'. Did you mean 'cursor-rules'? Run orchestrate --help.")]
    [Arguments(new[] { "updat" }, "Unknown command 'updat'. Did you mean 'update'? Run orchestrate --help.")]
    [Arguments(new[] { "skil" }, "Unknown command 'skil'. Did you mean 'skill'? Run orchestrate --help.")]
    [Arguments(new[] { "model" }, "Unknown command 'model'. Did you mean 'models'? Run orchestrate --help.")]
    [Arguments(new[] { "hartbeat" }, "Unknown command 'hartbeat'. Did you mean 'heartbeat'? Run orchestrate --help.")]
    [Arguments(new[] { "hlep" }, "Unknown command 'hlep'. Did you mean 'help'? Run orchestrate --help.")]
    [Arguments(new[] { "tall" }, "Unknown command 'tall'. Run orchestrate --help.")]
    [Arguments(new[] { "x" }, "Unknown command 'x'. Run orchestrate --help.")]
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
    public async Task The_command_name_is_checked_before_any_flag()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("frobnicate", "--tools");

        await Assert.That(run.Stderr).IsEqualTo(Err("Unknown command 'frobnicate'. Run orchestrate --help."));
    }

    [Test]
    public async Task Command_names_are_case_insensitive()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("DOCTOR");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).StartsWith($"Home: {sandbox.Home}");
    }

    // the flags each config command reads, from docs/specs/cli.md
    static readonly (string Command, string[] Accepted)[] Table =
    [
        ("install", ["--tools", "--dry-run", "--backup"]),
        ("uninstall", ["--tools", "--dry-run"]),
        ("status", []),
        ("doctor", []),
        ("init-project", ["--tools", "--apply"]),
        ("cursor-rules", ["--print"]),
        ("update", ["--dry-run"]),
        ("skill", []),
    ];

    static readonly string[] AllFlags = ["--tools", "--dry-run", "--backup", "--apply", "--print"];

    public static IEnumerable<(string Command, string Flag)> UnusedFlags() =>
        Table.SelectMany(row => AllFlags.Where(flag => !row.Accepted.Contains(flag)).Select(flag => (row.Command, flag)));

    [Test]
    [MethodDataSource(nameof(UnusedFlags))]
    public async Task A_config_command_rejects_a_flag_it_does_not_use(string command, string flag)
    {
        using var sandbox = Sandbox.Create();

        var bare = await sandbox.RunAsync(command, flag);
        var withValue = await sandbox.RunAsync(command, flag, "codex");
        var equals = await sandbox.RunAsync(command, flag == "--tools" ? "--tools=codex" : flag);

        await Assert.That(bare.ExitCode).IsEqualTo(2);
        await Assert.That(bare.Stdout).IsEmpty();
        await Assert.That(bare.Stderr).IsEqualTo(Err($"Unknown option '{flag}'."));
        await Assert.That(withValue.Stderr).IsEqualTo(Err($"Unknown option '{flag}'."));
        await Assert.That(equals.Stderr).IsEqualTo(Err($"Unknown option '{(flag == "--tools" ? "--tools=codex" : flag)}'."));
        await Assert.That(File.Exists(sandbox.StatePath)).IsFalse();
    }

    [Test]
    [Arguments("install", new[] { "--tools", "codex", "--dry-run", "--backup" })]
    [Arguments("install", new[] { "--tools=codex", "--dry-run" })]
    [Arguments("uninstall", new[] { "--tools", "codex", "--dry-run" })]
    [Arguments("init-project", new[] { "--tools", "codex", "--apply" })]
    [Arguments("init-project", new[] { "--tools=codex" })]
    [Arguments("cursor-rules", new[] { "--print" })]
    [Arguments("update", new[] { "--dry-run" })]
    [Arguments("status", new string[0])]
    [Arguments("doctor", new string[0])]
    public async Task A_config_command_still_accepts_the_flags_it_uses(string command, string[] flags)
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync([command, .. flags]);

        await Assert.That(run.Stderr).IsEmpty();
        await Assert.That(run.ExitCode).IsEqualTo(0);
    }

    [Test]
    public async Task The_first_flag_that_is_wrong_is_the_one_reported()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("status", "--print", "--bogus");

        await Assert.That(run.Stderr).IsEqualTo(Err("Unknown option '--print'."));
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
    public async Task Update_dry_run_prints_one_line()
    {
        using var sandbox = Sandbox.Create();

        var run = await sandbox.RunAsync("update", "--dry-run");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).StartsWith("DRY-RUN: would anonymously download the latest stable public release for ");
    }
}
