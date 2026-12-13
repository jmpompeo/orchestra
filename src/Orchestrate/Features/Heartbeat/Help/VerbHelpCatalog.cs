namespace Orchestrate.Features.Heartbeat;

// the help text per verb. examples are the calls skills/prep and skills/kickoff make
static class VerbHelpCatalog
{
    const string DIR_MEANING = "The run directory. It holds heartbeat.js and dashboard.html; create it once with init.";
    const string NO_STDIN = "Nothing.";
    const string STATE_ONLY = "heartbeat.js in the run directory (replaced atomically under .heartbeat.lock).";

    static readonly FlagHelp Dir = new("--dir PATH", true, DIR_MEANING);

    public static readonly VerbHelp[] All =
    [
        new("init",
            "Create a run directory with its state file and the dashboard.",
            "orchestrate heartbeat init --dir PATH --run-id ID --total-tasks N --time-budget-minutes N --stale-after-seconds N [--token-budget N]",
            [
                new("--dir PATH", true, "Run directory. Created when missing. Linked paths are refused."),
                new("--run-id ID", true, "Name of this run. 1 to 128 characters, no control characters."),
                new("--total-tasks N", true, "Number of tasks in the run. Positive integer. `event --total-tasks` can raise it later."),
                new("--time-budget-minutes N", true, "Time budget in minutes. Positive integer. The clock starts at the first `started` event."),
                new("--stale-after-seconds N", true, "Seconds without a hook stamp or report before status calls it stale. Positive integer."),
                new("--token-budget N", false, "Token cap. Positive integer, counted in tokens. Set it only after a native collector is proven to report usage."),
            ],
            NO_STDIN,
            "heartbeat.js and dashboard.html in the run directory. Refuses an existing run, and an existing dashboard.html it does not own.",
            "The path of heartbeat.js.",
            [
                "orchestrate heartbeat init --dir /work/runs/api-cleanup --run-id api-cleanup --total-tasks 6 --time-budget-minutes 120 --stale-after-seconds 600",
                "orchestrate heartbeat init --dir /work/runs/api-cleanup --run-id api-cleanup --total-tasks 6 --time-budget-minutes 120 --stale-after-seconds 600 --token-budget 2000000",
            ]),
        new("event",
            "Record that a task started, finished, blocked or failed.",
            "orchestrate heartbeat event --dir PATH --task ID --status started|finished|blocked|failed --reason TEXT [--total-tasks N]",
            [
                Dir,
                new("--task ID", true, "Task id. 1 to 128 characters, no control characters."),
                new("--status STATUS", true, "One of started, finished, blocked, failed. The first `started` starts the time budget."),
                new("--reason TEXT", true, "Short why. Up to 4096 characters. For a blocked task use `decision-ID: short question`."),
                new("--total-tasks N", false, "Raise the task count. Positive integer, never lower than the current count."),
            ],
            NO_STDIN,
            STATE_ONLY,
            "Nothing. Exit 0 means the event is recorded.",
            [
                "orchestrate heartbeat event --dir /work/runs/api-cleanup --task T1 --status started --reason \"start schema work\"",
                "orchestrate heartbeat event --dir /work/runs/api-cleanup --task T2 --status blocked --reason \"decision-D1: keep the v1 route?\"",
            ]),
        new("report",
            "Publish the full run report the dashboard shows.",
            "orchestrate heartbeat report --dir PATH --file REPORT.json --source TEXT",
            [
                Dir,
                new("--file PATH", true, "Report JSON, at most 1,000,000 bytes. Do not put `source` or `updatedAt` in it, the writer sets them."),
                new("--source TEXT", true, "What the report is based on, such as kickoff:progress.md. Up to 256 characters, no control characters."),
            ],
            NO_STDIN,
            STATE_ONLY + " Each call replaces the whole previous report.",
            "Nothing. Exit 0 means the report is stored; on any error the old report stays.",
            [
                "orchestrate heartbeat report --dir /work/runs/api-cleanup --file /work/runs/api-cleanup/report.json --source prep:brief.md",
                "orchestrate heartbeat report --dir /work/runs/api-cleanup --file /work/runs/api-cleanup/report.json --source kickoff:progress.md",
            ],
            "Report fields, all required: outcome, phase (pending|progressing|validating|retrying|blocked|awaiting-input|resumed|completed), "
            + "current, next, changes (up to 30 strings), tasks (1 to 200 of id, name, state pending|in-progress|implemented|verified, evidence), "
            + "action ({needed, blocks} or null; required for blocked and awaiting-input), implementation (pending|in-progress|complete), "
            + "validation (pending|in-progress|passed|failed), outcomeStatus (unverified|achieved|not-achieved), outcomeEvidence."),
        new("dashboard",
            "Create dashboard.html, or refresh it when it is unchanged and owned by this run.",
            "orchestrate heartbeat dashboard --dir PATH",
            [Dir],
            NO_STDIN,
            "dashboard.html, and its SHA-256 in heartbeat.js. Refuses a modified, unowned or linked dashboard.html.",
            "The path of dashboard.html.",
            [
                "orchestrate heartbeat dashboard --dir /work/runs/api-cleanup",
                "mv /work/runs/api-cleanup/dashboard.html /work/runs/api-cleanup/dashboard.mine.html && orchestrate heartbeat dashboard --dir /work/runs/api-cleanup",
            ]),
        new("usage",
            "Record an absolute token total from a native source.",
            "orchestrate heartbeat usage --dir PATH --source SOURCE --session-id ID --tokens-used N",
            [
                Dir,
                new("--source SOURCE", true, "One of codex-app-server, codex-exec, codex-goal, claude-otel, cursor-sdk. A run accepts one source only."),
                new("--session-id ID", true, "The native session id. It must equal the id the run is bound to."),
                new("--tokens-used N", true, "Cumulative total for that session, in tokens. Zero or more. A later lower value is ignored."),
            ],
            NO_STDIN,
            STATE_ONLY,
            "Nothing. Exit 0 means the sample was accepted or safely ignored.",
            [
                "orchestrate heartbeat usage --dir /work/runs/api-cleanup --source cursor-sdk --session-id 0b6e4c52 --tokens-used 184200",
                "orchestrate heartbeat usage --dir /work/runs/api-cleanup --source codex-goal --session-id 019a3c10 --tokens-used 92000",
            ]),
        new("collect-codex",
            "Read Codex JSONL on stdin and record its token usage.",
            "orchestrate heartbeat collect-codex --dir PATH [--session-id ID] [--stream-id ID]",
            [
                Dir,
                new("--session-id ID", false, "Only count this thread, and fail when the stream is another one."),
                new("--stream-id ID", false, "Id of this invocation, up to 100 characters. Required for `codex exec --json`, where it keeps a replayed stream from counting twice."),
            ],
            "Codex JSONL, one event per line, at most 1 MiB each: app-server thread/tokenUsage/updated notifications, or codex exec thread.started, turn.started, turn.completed and turn.failed events.",
            STATE_ONLY + " The first thread.started binds an unbound run to that thread.",
            "Nothing. Exit 2 when the stream breaks, or ends before a completed turn with usage.",
            [
                "codex exec --json -C . --full-auto - < kickoff-prompt.md | orchestrate heartbeat collect-codex --dir /work/runs/api-cleanup --stream-id api-cleanup-run-1",
                "orchestrate heartbeat collect-codex --dir /work/runs/api-cleanup --session-id 019a3c10 < app-server.jsonl",
            ]),
        new("collect-claude",
            "Listen on loopback for Claude Code telemetry and record its token usage.",
            "orchestrate heartbeat collect-claude --dir PATH --session-id ID --port N",
            [
                Dir,
                new("--session-id ID", true, "The Claude session id. Bind it first with `heartbeat bind`; samples from other sessions are dropped."),
                new("--port N", true, "TCP port on 127.0.0.1, 1 to 65535."),
            ],
            NO_STDIN,
            STATE_ONLY,
            "`Claude usage collector ready on 127.0.0.1:PORT` once it is listening. It then runs until you stop it. It accepts OTLP/HTTP JSON at POST /v1/metrics with cumulative claude_code.token.usage counters.",
            [
                "orchestrate heartbeat bind --dir /work/runs/api-cleanup --session-id 5f1d9a3e-7c42-4b8a-9e10-2d6c4f8a1b73",
                "orchestrate heartbeat collect-claude --dir /work/runs/api-cleanup --session-id 5f1d9a3e-7c42-4b8a-9e10-2d6c4f8a1b73 --port 4318",
            ]),
        new("bind",
            "Bind the run to a native agent session id.",
            "orchestrate heartbeat bind --dir PATH --session-id ID [--replace [--expected-session-id OLD]]",
            [
                Dir,
                new("--session-id ID", true, "The native session id. 1 to 128 characters, no control characters."),
                new("--replace", false, "A switch with no value. Rebind a run that is bound to another session, for a resumed session with a new id."),
                new("--expected-session-id OLD", false, "With --replace only. Fail unless the run is still bound to OLD, so two resumes cannot race."),
            ],
            NO_STDIN,
            STATE_ONLY + " A new binding resets hookState to waiting and clears lastHookAt.",
            "Nothing. Binding the same id again is fine; a different id without --replace exits 2.",
            [
                "orchestrate heartbeat bind --dir /work/runs/api-cleanup --session-id 019a3c10",
                "orchestrate heartbeat bind --dir /work/runs/api-cleanup --session-id 019a4d77 --replace --expected-session-id 019a3c10",
            ]),
        new("hook",
            "Stamp run liveness from a native hook payload on stdin.",
            "orchestrate heartbeat hook --dir PATH",
            [Dir],
            "One JSON object with a session_id string and hook_event_name PostToolUse or Stop (hookEventName and event also work). The payload is never stored.",
            STATE_ONLY + " An unbound run records a probe (lastProbeAt, lastProbeSessionId). The bound session sets lastHookAt and hookState active or stopped. Other sessions are ignored.",
            "Nothing.",
            [
                "echo '{\"session_id\":\"019a3c10\",\"hook_event_name\":\"PostToolUse\"}' | orchestrate heartbeat hook --dir /work/runs/api-cleanup",
                "orchestrate heartbeat hook --dir /work/runs/api-cleanup   # as the PostToolUse and Stop command in .codex/hooks.json or .claude/settings.local.json",
            ]),
        new("status",
            "Print the run summary as one line of JSON.",
            "orchestrate heartbeat status --dir PATH",
            [Dir],
            NO_STDIN,
            "Nothing. It only reads, under the lock.",
            "One JSON object: runId, totalTasks, done, remaining, blockedTasks, elapsedSeconds, createdAt, startedAt, boundSessionId, "
            + "lastHookAt, hookState, stale, timeOverBudget, tokensOverBudget, snapshot, reportStale, tokensUsed, tokenBudget, usageSource, "
            + "failureCounts, stopRecommended, count. A null tokensUsed means no sample arrived, not zero.",
            [
                "orchestrate heartbeat status --dir /work/runs/api-cleanup",
                "orchestrate heartbeat status --dir \"C:\\work\\runs\\api cleanup\"",
            ]),
    ];

    public static VerbHelp For(string verb) => All.First(h => h.Verb == verb);
}
