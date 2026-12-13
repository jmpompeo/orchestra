using System.Runtime.InteropServices;

namespace Orchestrate.Tests;

// --help is the one thing allowed to differ from the previous release, so these pin what it looks like now
public class HelpTests
{
    const int MAX_WIDTH = 100;

    static readonly string[] Commands = ["install", "uninstall", "status", "doctor", "init-project", "cursor-rules", "update", "skill", "models", "heartbeat"];

    static async Task<Captured> Help(params string[] args)
    {
        using var sandbox = Sandbox.Create();
        return await sandbox.RunAsync(args);
    }

    // the heartbeat row is owned by the heartbeat port, so the snapshot leaves it out
    static string WithoutHeartbeat(string text) => string.Join('\n', text.Replace("\r\n", "\n").Split('\n').Where(line => !line.StartsWith("  heartbeat ", StringComparison.Ordinal)));

    [Test]
    public async Task Root_help_is_one_dense_screen()
    {
        var help = await Help("--help");

        await Assert.That(help.ExitCode).IsEqualTo(0);
        await Assert.That(help.Stderr).IsEmpty();
        await Assert.That(WithoutHeartbeat(help.Stdout)).IsEqualTo("""
            Usage: orchestrate <command> [options]

            Installs and maintains Orchestra, a portable AI engineering workflow (skills, subagent definitions
            and shared policy) for Codex, Claude Code and Cursor. It tracks what it wrote, so it never
            overwrites a file you changed.

              -h, --help                Show this message and exit
                  --version             Show the version and runtime id and exit

              install                   Install the workflow into your home directory
              uninstall                 Remove the files install wrote, keeping any you changed
              status                    Show the state file and how many files the CLI owns per tool
              doctor                    Show the paths the CLI uses and the skills it bundles
              init-project              Create the agent files in the current project (preview until --apply)
              cursor-rules              Print the rules to paste into Cursor's user rules
              update                    Replace this executable with the latest release
              skill                     Print the agent skill (SKILL.md) for this CLI
              models                    Compare model assignments with installed agents (read-only)
              help                      Long help for a command, same as <command> --help

            Examples:
              orchestrate install --tools claude --dry-run      preview what install would write
              orchestrate install --tools codex,claude          install for Codex and Claude Code
              orchestrate init-project --tools claude --apply   create CLAUDE.md and docs/ in this project
              orchestrate uninstall --tools claude              remove only files you left unchanged

            Exit codes: 0 ok, 2 error or bad usage (the message is on stderr as 'Error: <message>').
            More: orchestrate help <command>

            """.Replace("\r\n", "\n"));
    }

    [Test]
    public async Task No_arguments_prints_the_root_help()
    {
        var bare = await Help();
        var flagged = await Help("--help");

        await Assert.That(bare.ExitCode).IsEqualTo(0);
        await Assert.That(bare.Stdout).IsEqualTo(flagged.Stdout);
    }

    [Test]
    public async Task Root_help_lists_every_command()
    {
        var help = await Help("--help");

        foreach (var command in Commands.Append("help"))
        {
            await Assert.That(help.Stdout).Contains($"  {command} ");
        }
    }

    [Test]
    public async Task No_help_line_is_wider_than_the_screen_it_was_written_for()
    {
        foreach (var command in Commands.Where(c => c != "heartbeat"))
        {
            var help = await Help(command, "--help");

            foreach (var line in help.Stdout.Split('\n'))
            {
                await Assert.That(line.TrimEnd('\r').Length).IsLessThanOrEqualTo(MAX_WIDTH);
            }
        }
    }

    [Test]
    public async Task A_command_help_is_the_same_whichever_way_it_is_asked_for()
    {
        foreach (var command in Commands.Where(c => c != "heartbeat"))
        {
            var direct = await Help(command, "--help");
            var short_ = await Help(command, "-h");
            var viaHelp = await Help("help", command);

            await Assert.That(direct.ExitCode).IsEqualTo(0);
            await Assert.That(short_.Stdout).IsEqualTo(direct.Stdout);
            await Assert.That(viaHelp.Stdout).IsEqualTo(direct.Stdout);
        }
    }

    [Test]
    public async Task Help_anywhere_in_a_config_command_line_prints_that_commands_help()
    {
        foreach (var (command, flags) in new (string, string[])[]
        {
            ("install", ["--tools", "codex", "--dry-run"]),
            ("uninstall", ["--tools", "claude"]),
            ("init-project", ["--apply"]),
            ("cursor-rules", ["--print"]),
            ("update", ["--dry-run"]),
            ("status", []),
            ("doctor", []),
            ("skill", []),
        })
        {
            var expected = await Help(command, "--help");

            foreach (var help in new[] { "--help", "-h" })
            {
                var last = await Help([command, .. flags, help]);
                var first = await Help([command, help, .. flags]);
                var middle = await Help([command, .. flags.Take(1), help, .. flags.Skip(1)]);

                foreach (var run in new[] { last, first, middle })
                {
                    await Assert.That(run.ExitCode).IsEqualTo(0);
                    await Assert.That(run.Stderr).IsEmpty();
                    await Assert.That(run.Stdout).IsEqualTo(expected.Stdout);
                }
            }
        }
    }

    [Test]
    public async Task Help_anywhere_wins_over_a_bad_or_missing_flag_value()
    {
        var expected = await Help("install", "--help");

        foreach (var args in new[] { new[] { "install", "--tools", "bogus", "--help" }, ["install", "--tools", "-h"], ["install", "--bogus", "--help"], ["install", "extra", "-h"] })
        {
            var run = await Help(args);

            await Assert.That(run.ExitCode).IsEqualTo(0);
            await Assert.That(run.Stdout).IsEqualTo(expected.Stdout);
        }
    }

    [Test]
    public async Task Help_after_an_option_in_models_and_heartbeat_prints_that_help()
    {
        var inspect = await Help("models", "inspect", "--help");
        var candidate = await Help("models", "candidate", "--help");
        var status = await Help("heartbeat", "status", "--help");

        foreach (var (args, expected) in new (string[], Captured)[]
        {
            (["models", "inspect", "--tool", "codex", "--help"], inspect),
            (["models", "inspect", "--evidence", "e.json", "-h"], inspect),
            (["models", "candidate", "--config", "c.conf", "--help"], candidate),
            (["models", "inspect", "--tool", "--help"], inspect),
            (["models", "inspect", "--tool", "-h"], inspect),
            (["models", "inspect", "--evidence", "-h", "--tool", "codex"], inspect),
            (["models", "candidate", "--config", "-h"], candidate),
            (["models", "candidate", "--results", "--help", "--config", "c.conf"], candidate),
            (["models", "inspect", "--bogus", "--help"], inspect),
            (["heartbeat", "status", "--dir", "x", "--help"], status),
            (["heartbeat", "status", "--dir", "x", "-h"], status),
        })
        {
            var run = await Help(args);

            await Assert.That(run.ExitCode).IsEqualTo(0);
            await Assert.That(run.Stderr).IsEmpty();
            await Assert.That(run.Stdout).IsEqualTo(expected.Stdout);
        }
    }

    [Test]
    public async Task An_unknown_command_with_help_right_after_it_is_still_the_root_help()
    {
        var root = await Help("--help");

        var run = await Help("frobnicate", "--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).IsEqualTo(root.Stdout);
    }

    [Test]
    public async Task Every_command_help_has_usage_examples_and_the_exit_codes()
    {
        foreach (var command in Commands.Where(c => c != "heartbeat"))
        {
            var help = await Help(command, "--help");

            await Assert.That(help.Stdout).StartsWith($"Usage: orchestrate {command} ");
            await Assert.That(help.Stdout).Contains("Examples:");
            await Assert.That(help.Stdout).Contains($"  orchestrate {command}");
            await Assert.That(help.Stdout).Contains("Exit codes: 0 ok, 2 error or bad usage");
        }
    }

    [Test]
    public async Task Install_help_documents_the_flags_and_what_install_never_does()
    {
        var help = await Help("install", "--help");

        await Assert.That(help.Stdout).Contains("--tools=TOOLS");
        await Assert.That(help.Stdout).Contains("--dry-run");
        await Assert.That(help.Stdout).Contains("--backup");
        await Assert.That(help.Stdout).Contains("It never overwrites a file you changed");
        await Assert.That(help.Stdout).Contains("<!-- orchestra:begin -->");
    }

    [Test]
    public async Task Init_project_help_says_it_previews_until_apply()
    {
        var help = await Help("init-project", "--help");

        await Assert.That(help.Stdout).Contains("preview until --apply");
        await Assert.That(help.Stdout).Contains("--apply");
    }

    [Test]
    public async Task Models_help_lists_both_subcommands_and_each_has_its_own_help()
    {
        var group = await Help("models", "--help");
        var inspect = await Help("models", "inspect", "--help");
        var candidate = await Help("help", "models");

        await Assert.That(group.Stdout).Contains("  inspect ");
        await Assert.That(group.Stdout).Contains("  candidate ");
        await Assert.That(inspect.Stdout).StartsWith("Usage: orchestrate models inspect ");
        await Assert.That(inspect.Stdout).Contains("--evidence=FILE");
        await Assert.That(candidate.Stdout).IsEqualTo(group.Stdout);
    }

    [Test]
    public async Task Help_for_an_unknown_topic_is_the_root_help_like_before()
    {
        var root = await Help("--help");
        var unknown = await Help("help", "frobnicate");
        var extra = await Help("help", "--bogus", "install");

        await Assert.That(unknown.ExitCode).IsEqualTo(0);
        await Assert.That(unknown.Stderr).IsEmpty();
        await Assert.That(unknown.Stdout).IsEqualTo(root.Stdout);
        await Assert.That(extra.Stdout).IsEqualTo(root.Stdout);
    }

    [Test]
    public async Task Help_for_a_known_command_ignores_what_follows()
    {
        var install = await Help("install", "--help");
        var extra = await Help("help", "install", "extra");

        await Assert.That(extra.ExitCode).IsEqualTo(0);
        await Assert.That(extra.Stdout).IsEqualTo(install.Stdout);
    }

    [Test]
    public async Task Version_is_the_version_and_the_runtime_id()
    {
        var version = await Help("--version");

        await Assert.That(version.ExitCode).IsEqualTo(0);
        await Assert.That(version.Stdout.Trim()).IsEqualTo($"0.0.0 ({RuntimeInformation.RuntimeIdentifier})");
    }
}
