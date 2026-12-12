using Orchestrate.Features.Heartbeat;

namespace Orchestrate.Tests.Heartbeat;

public class HeartbeatHelpTests
{
    static string Lf(string text) => text.Replace("\r\n", "\n");

    [Test]
    public async Task Overview_lists_every_verb_with_a_description_and_explains_the_run_directory()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stderr).IsEmpty();
        await Assert.That(Lf(run.Stdout)).IsEqualTo("""
            orchestrate heartbeat: record and read the live state of one long-running agent run

            A run directory (--dir) holds one run: heartbeat.js (the state, loaded by the dashboard),
            dashboard.html (the local page that renders it) and a lock file. Create it once with
            init, then every other verb reads or updates it.

            Usage: orchestrate heartbeat <verb> --dir PATH [options]
                   orchestrate heartbeat <verb> --help

            Verbs:
              init            Create a run directory with its state file and the dashboard
              event           Record that a task started, finished, blocked or failed
              report          Publish the full run report the dashboard shows
              dashboard       Create dashboard.html, or refresh it when it is unchanged and owned by this run
              usage           Record an absolute token total from a native source
              collect-codex   Read Codex JSONL on stdin and record its token usage
              collect-claude  Listen on loopback for Claude Code telemetry and record its token usage
              bind            Bind the run to a native agent session id
              hook            Stamp run liveness from a native hook payload on stdin
              status          Print the run summary as one line of JSON

            Examples:
              orchestrate heartbeat init --dir /work/runs/api-cleanup --run-id api-cleanup --total-tasks 6 --time-budget-minutes 120 --stale-after-seconds 600
              orchestrate heartbeat status --dir /work/runs/api-cleanup
              orchestrate heartbeat <verb> --help   flags, units and examples for one verb

            Exit codes: 0 ok, 2 invalid input or a refused action (the message is on stderr).

            """.Lf());
    }

    [Test]
    public async Task No_arguments_print_the_overview()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.RunAsync([]);
        var help = await hb.Hb("--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).IsEqualTo(help.Stdout);
    }

    [Test]
    public async Task Short_help_prints_the_overview()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("-h");
        var help = await hb.Hb("--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).IsEqualTo(help.Stdout);
    }

    [Test]
    public async Task Init_help_snapshot()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("init", "--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(Lf(run.Stdout)).IsEqualTo("""
            orchestrate heartbeat init: Create a run directory with its state file and the dashboard.

            Usage: orchestrate heartbeat init --dir PATH --run-id ID --total-tasks N --time-budget-minutes N --stale-after-seconds N [--token-budget N]

            Flags:
              --dir PATH                required. Run directory. Created when missing. Linked paths are refused.
              --run-id ID               required. Name of this run. 1 to 128 characters, no control characters.
              --total-tasks N           required. Number of tasks in the run. Positive integer. `event --total-tasks` can raise it later.
              --time-budget-minutes N   required. Time budget in minutes. Positive integer. The clock starts at the first `started` event.
              --stale-after-seconds N   required. Seconds without a hook stamp or report before status calls it stale. Positive integer.
              --token-budget N          optional. Token cap. Positive integer, counted in tokens. Set it only after a native collector is proven to report usage.

            Reads from stdin: Nothing.
            Writes: heartbeat.js and dashboard.html in the run directory. Refuses an existing run, and an existing dashboard.html it does not own.
            Prints: The path of heartbeat.js.

            Examples:
              orchestrate heartbeat init --dir /work/runs/api-cleanup --run-id api-cleanup --total-tasks 6 --time-budget-minutes 120 --stale-after-seconds 600
              orchestrate heartbeat init --dir /work/runs/api-cleanup --run-id api-cleanup --total-tasks 6 --time-budget-minutes 120 --stale-after-seconds 600 --token-budget 2000000

            Exit codes: 0 ok, 2 invalid input or a refused action (the message is on stderr).

            """.Lf());
    }

    [Test]
    public async Task Event_help_snapshot_names_the_valid_status_values()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("event", "--help");

        await Assert.That(Lf(run.Stdout)).IsEqualTo("""
            orchestrate heartbeat event: Record that a task started, finished, blocked or failed.

            Usage: orchestrate heartbeat event --dir PATH --task ID --status started|finished|blocked|failed --reason TEXT [--total-tasks N]

            Flags:
              --dir PATH                required. The run directory. It holds heartbeat.js and dashboard.html; create it once with init.
              --task ID                 required. Task id. 1 to 128 characters, no control characters.
              --status STATUS           required. One of started, finished, blocked, failed. The first `started` starts the time budget.
              --reason TEXT             required. Short why. Up to 4096 characters. For a blocked task use `decision-ID: short question`.
              --total-tasks N           optional. Raise the task count. Positive integer, never lower than the current count.

            Reads from stdin: Nothing.
            Writes: heartbeat.js in the run directory (replaced atomically under .heartbeat.lock).
            Prints: Nothing. Exit 0 means the event is recorded.

            Examples:
              orchestrate heartbeat event --dir /work/runs/api-cleanup --task T1 --status started --reason "start schema work"
              orchestrate heartbeat event --dir /work/runs/api-cleanup --task T2 --status blocked --reason "decision-D1: keep the v1 route?"

            Exit codes: 0 ok, 2 invalid input or a refused action (the message is on stderr).

            """.Lf());
    }

    [Test]
    public async Task Hook_help_snapshot_names_what_it_reads_on_stdin()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("hook", "--help");

        await Assert.That(Lf(run.Stdout)).IsEqualTo("""
            orchestrate heartbeat hook: Stamp run liveness from a native hook payload on stdin.

            Usage: orchestrate heartbeat hook --dir PATH

            Flags:
              --dir PATH                required. The run directory. It holds heartbeat.js and dashboard.html; create it once with init.

            Reads from stdin: One JSON object with a session_id string and hook_event_name PostToolUse or Stop (hookEventName and event also work). The payload is never stored.
            Writes: heartbeat.js in the run directory (replaced atomically under .heartbeat.lock). An unbound run records a probe (lastProbeAt, lastProbeSessionId). The bound session sets lastHookAt and hookState active or stopped. Other sessions are ignored.
            Prints: Nothing.

            Examples:
              echo '{"session_id":"019a3c10","hook_event_name":"PostToolUse"}' | orchestrate heartbeat hook --dir /work/runs/api-cleanup
              orchestrate heartbeat hook --dir /work/runs/api-cleanup   # as the PostToolUse and Stop command in .codex/hooks.json or .claude/settings.local.json

            Exit codes: 0 ok, 2 invalid input or a refused action (the message is on stderr).

            """.Lf());
    }

    [Test]
    public async Task Help_does_not_need_a_run_and_touches_no_files()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("status", "--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(Directory.Exists(hb.RunDir)).IsFalse();
    }

    [Test]
    public async Task Help_for_an_unknown_verb_is_still_the_legacy_error()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("bogus", "--help");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo("Error: Unknown heartbeat action 'bogus'." + Environment.NewLine);
    }

    [Test]
    public async Task Every_verb_help_has_usage_flags_two_examples_and_no_escape_bytes()
    {
        using var hb = new HeartbeatHarness();

        foreach (var verb in VerbRules.Verbs)
        {
            var run = await hb.Hb(verb, "--help");

            await Assert.That(run.ExitCode).IsEqualTo(0);
            await Assert.That(run.Stdout).Contains($"orchestrate heartbeat {verb}:");
            await Assert.That(run.Stdout).Contains("Usage: orchestrate heartbeat " + verb);
            await Assert.That(run.Stdout).Contains("--dir PATH");
            await Assert.That(run.Stdout).Contains("Reads from stdin:");
            await Assert.That(run.Stdout.Contains('\u001b')).IsFalse();
            var examples = run.Stdout.Split("Examples:")[1].Split("Exit codes:")[0]
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Length;
            await Assert.That(examples).IsGreaterThanOrEqualTo(2);
        }
    }

    [Test]
    public async Task Every_flag_a_verb_accepts_is_documented_in_its_help()
    {
        using var hb = new HeartbeatHarness();

        foreach (var verb in VerbRules.Verbs)
        {
            var run = await hb.Hb(verb, "--help");
            foreach (var flag in VerbRules.AllowedFlags(verb))
            {
                await Assert.That(run.Stdout).Contains($"  --{flag}");
            }
        }
    }
}
