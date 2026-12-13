using System.Text.Json.Nodes;

namespace Orchestrate.Parity;

// init, status, event, bind, hook, dashboard, option parsing and the uninitialized-run errors
public static class HeartbeatScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        foreach (var args in new[] { new string[] { }, ["--help"], ["-h"], ["--help", "extra"] })
        {
            yield return ScenarioBuilder.New("heartbeat/help-" + (args.Length == 0 ? "no-args" : string.Join('-', args).Replace("--", "", StringComparison.Ordinal))).Expect(Deltas.HELP_TEXT).Run(["heartbeat", .. args]);
        }
        yield return ScenarioBuilder.New("heartbeat/unknown-verb").Run("heartbeat", "bogus");
        yield return ScenarioBuilder.New("heartbeat/help-word-is-an-unknown-verb").Run("heartbeat", "help");
        yield return ScenarioBuilder.New("heartbeat/verb-is-case-sensitive").Run("heartbeat", "STATUS", "--dir", Fx.HB_DIR);

        // option parsing, shared by every verb
        yield return ScenarioBuilder.New("heartbeat/option-positional-argument").Run("heartbeat", "status", "run");
        yield return ScenarioBuilder.New("heartbeat/option-bare-double-dash").Run("heartbeat", "status", "--");
        yield return ScenarioBuilder.New("heartbeat/option-missing-value").Run("heartbeat", "status", "--dir");
        yield return ScenarioBuilder.New("heartbeat/option-value-is-a-flag").Run("heartbeat", "status", "--dir", "--other");
        yield return ScenarioBuilder.New("heartbeat/option-empty-equals-value").Run("heartbeat", "status", "--dir=");
        yield return ScenarioBuilder.New("heartbeat/option-equals-form-works").Run(Hb.Init()).Run("heartbeat", "status", "--dir={project}/run");
        yield return ScenarioBuilder.New("heartbeat/option-value-with-equals-inside").Run("heartbeat", "init", "--dir={project}/run", "--run-id=a=b", "--total-tasks=1", "--time-budget-minutes=1", "--stale-after-seconds=1");
        yield return ScenarioBuilder.New("heartbeat/option-duplicate").Run("heartbeat", "status", "--dir", "a", "--dir", "b");
        yield return ScenarioBuilder.New("heartbeat/option-separate-value-may-not-start-with-dashes").Run(Hb.Init()).Run(Hb.Event("T1", "started", "--why"));
        yield return ScenarioBuilder.New("heartbeat/option-equals-value-may-start-with-dashes").Run(Hb.Init()).Run("heartbeat", "event", "--dir", Fx.HB_DIR, "--task", "T1", "--status", "started", "--reason=--why").Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/option-replace-with-value").Run(Hb.Init()).Run(Hb.Bind("s1", "--replace=yes"));
        yield return ScenarioBuilder.New("heartbeat/option-replace-twice").Run(Hb.Init()).Run(Hb.Bind("s1", "--replace", "--replace"));
        yield return ScenarioBuilder.New("heartbeat/dir-required-for-status").Run("heartbeat", "status", "--dir=   ");
        foreach (var verb in new[] { "init", "event", "report", "dashboard", "usage", "collect-codex", "collect-claude", "bind", "hook", "status" })
        {
            yield return ScenarioBuilder.New("heartbeat/invalid-flag-for-" + verb).Run("heartbeat", verb, "--bogus", "x");
            yield return ScenarioBuilder.New("heartbeat/missing-dir-for-" + verb).Run("heartbeat", verb);
            if (verb != "init")
            {
                yield return ScenarioBuilder.New("heartbeat/uninitialized-run-for-" + verb).Seed(sb => sb.Mkdir("project/run")).Run(UninitializedArgs(verb));
                yield return ScenarioBuilder.New("heartbeat/directory-missing-for-" + verb).Run(UninitializedArgs(verb, "{project}/never/made"));
            }
        }
        yield return ScenarioBuilder.New("heartbeat/flag-from-another-verb-init-with-task").Run(Hb.Init(extra: ["--task", "T1"]));
        yield return ScenarioBuilder.New("heartbeat/flag-from-another-verb-status-with-source").Run("heartbeat", "status", "--dir", Fx.HB_DIR, "--source", "x");
        yield return ScenarioBuilder.New("heartbeat/flag-from-another-verb-hook-with-session").Run("heartbeat", "hook", "--dir", Fx.HB_DIR, "--session-id", "x");
        yield return ScenarioBuilder.New("heartbeat/flag-from-another-verb-dashboard-with-replace").Run("heartbeat", "dashboard", "--dir", Fx.HB_DIR, "--replace");

        // init
        yield return ScenarioBuilder.New("heartbeat/init-minimal").Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-with-token-budget").Run(Hb.Init(extra: ["--token-budget", "5000"])).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/init-creates-nested-directories").Run("heartbeat", "init", "--dir", "{project}/a/b/c", "--run-id", "r", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1");
        yield return ScenarioBuilder.New("heartbeat/init-relative-dir-uses-cwd").Run("heartbeat", "init", "--dir", "rel/run", "--run-id", "r", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1");
        yield return ScenarioBuilder.New("heartbeat/init-twice-refuses").Run(Hb.Init()).Run(Hb.Init("run-2"));
        yield return ScenarioBuilder.New("heartbeat/init-run-id-with-spaces-ok").Run(Hb.Init("run with spaces"));
        yield return ScenarioBuilder.New("heartbeat/init-run-id-128-ok").Run(Hb.Init(new string('r', 128)));
        yield return ScenarioBuilder.New("heartbeat/init-run-id-129-rejected").Run(Hb.Init(new string('r', 129)));
        yield return ScenarioBuilder.New("heartbeat/init-run-id-whitespace-rejected").Run(Hb.Init(" "));
        yield return ScenarioBuilder.New("heartbeat/init-run-id-control-character-rejected").Run(Hb.Init("bad\tid"));
        yield return ScenarioBuilder.New("heartbeat/init-run-id-unicode-ok").Run(Hb.Init("run-\u00e9\u4e2d"));
        foreach (var missing in new[] { "--run-id", "--total-tasks", "--time-budget-minutes", "--stale-after-seconds" })
        {
            yield return ScenarioBuilder.New("heartbeat/init-missing" + missing).Run(WithoutOption(Hb.Init(), missing));
        }
        foreach (var (option, value) in new[] { ("--total-tasks", "0"), ("--total-tasks", "-1"), ("--total-tasks", "abc"), ("--total-tasks", "1.5"), ("--total-tasks", "2147483648"), ("--time-budget-minutes", "0"), ("--stale-after-seconds", "x"), ("--token-budget", "0"), ("--token-budget", "-5"), ("--token-budget", "9223372036854775808") })
        {
            yield return ScenarioBuilder.New("heartbeat/init-bad-value" + option + "-" + value.Replace("-", "neg", StringComparison.Ordinal).Replace(".", "dot", StringComparison.Ordinal))
                .Run(ReplaceOption(Hb.Init(extra: option == "--token-budget" ? new[] { "--token-budget", "1" } : Array.Empty<string>()), option, value));
        }
        yield return ScenarioBuilder.New("heartbeat/init-token-budget-max-long").Run(Hb.Init(extra: ["--token-budget", "9223372036854775807"])).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/init-dir-is-a-file")
            .Seed(sb => sb.Write("project/run", "file"))
            .Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-ancestor-is-a-file")
            .Seed(sb => sb.Write("project/a", "file"))
            .Run("heartbeat", "init", "--dir", "{project}/a/b", "--run-id", "r", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1");
        yield return ScenarioBuilder.New("heartbeat/init-junction-dir-refused")
            .Seed(sb => sb.Junction("project/run", "project/elsewhere"))
            .Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-junction-ancestor-refused")
            .Seed(sb => sb.Junction("project/link", "project/elsewhere"))
            .Run("heartbeat", "init", "--dir", "{project}/link/run", "--run-id", "r", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1");
        yield return ScenarioBuilder.New("heartbeat/init-existing-unowned-dashboard-preserved")
            .Seed(sb => sb.Write("project/run/dashboard.html", "<p>mine</p>"))
            .Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-dashboard-is-a-directory")
            .Seed(sb => sb.Mkdir("project/run/dashboard.html"))
            .Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-existing-heartbeat-file-refuses")
            .Seed(sb => sb.Write("project/run/heartbeat.js", "anything"))
            .Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-existing-empty-dir-ok")
            .Seed(sb => sb.Mkdir("project/run"))
            .Run(Hb.Init());
        yield return ScenarioBuilder.New("heartbeat/init-lock-file-is-linked")
            .Seed(sb =>
            {
                sb.Mkdir("project/run");
                sb.Junction("project/run/.heartbeat.lock", "project/elsewhere");
            })
            .Run(Hb.Init());

        // status
        yield return ScenarioBuilder.New("heartbeat/status-fresh").Run(Hb.Init()).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-after-events-and-bind")
            .Run(Hb.Init())
            .Run(Hb.Bind("sess-1"))
            .Run(Hb.Event("T1", "started", "go"))
            .Run(Hb.Event("T1", "finished", "done"))
            .Run(Hb.Event("T2", "blocked", "waiting"))
            .Run(Hb.Event("T3", "failed", "boom"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-time-over-budget")
            .Run(Hb.Init(minutes: "1"))
            .Run(Hb.Event("T1", "started", "go"))
            .Do("move the run two hours into the past", sb => Hb.Backdate(sb, TimeSpan.FromHours(2)))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-stale-active-hook")
            .Run(Hb.Init(stale: "60"))
            .Run(Hb.Bind("sess-1"))
            .RunIn("""{"session_id":"sess-1","hook_event_name":"PostToolUse"}""", Hb.Cmd("hook"))
            .Do("move the run two hours into the past", sb => Hb.Backdate(sb, TimeSpan.FromHours(2)))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-tokens-over-budget")
            .Run(Hb.Init(extra: ["--token-budget", "100"]))
            .Run(Hb.Bind("sess-1"))
            .Run(Hb.Usage("cursor-sdk", "sess-1", "100"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-repeated-failure-recommends-stop")
            .Run(Hb.Init())
            .Run(Hb.Event("T1", "failed", "same reason"))
            .Run(Hb.Event("T1", "failed", "same reason"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-different-failure-reasons-do-not-stop")
            .Run(Hb.Init())
            .Run(Hb.Event("T1", "failed", "one"))
            .Run(Hb.Event("T1", "failed", "two"))
            .Run(Hb.Event("T2", "failed", "one"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-latest-event-wins-and-remaining-clamps")
            .Run(Hb.Init(tasks: "1"))
            .Run(Hb.Event("T1", "finished", "a"))
            .Run(Hb.Event("T2", "finished", "b"))
            .Run(Hb.Event("T1", "started", "again"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-report-stale")
            .Run(Hb.Init(stale: "30"))
            .Do("write a snapshot", sb => sb.Write("project/snap.json", Hb.Snapshot()))
            .Run(Hb.Cmd("report", "--file", "{project}/snap.json", "--source", "kickoff:progress.md"))
            .Do("move the run two hours into the past", sb => Hb.Backdate(sb, TimeSpan.FromHours(2)))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-blocked-tasks-sorted-ordinal")
            .Run(Hb.Init(tasks: "5"))
            .Run(Hb.Event("b", "blocked", "x"))
            .Run(Hb.Event("B", "blocked", "x"))
            .Run(Hb.Event("a", "blocked", "x"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-done-above-total-clamps-remaining")
            .Run(Hb.Init(tasks: "1"))
            .Run(Hb.Event("T1", "finished", "a"))
            .Run(Hb.Event("T2", "finished", "b"))
            .Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/status-not-started-has-zero-elapsed").Run(Hb.Init()).Run(Hb.Event("T1", "blocked", "x")).Run(Hb.Cmd("status"));
        foreach (var (name, script) in new (string, string)[]
        {
            ("wrong-prefix", "var x = {};"),
            ("missing-semicolon", Hb.PREFIX + "{}"),
            ("invalid-json", Hb.PREFIX + "{;"),
            ("null-state", Hb.PREFIX + "null;"),
            ("empty-object", Hb.PREFIX + "{};"),
            ("empty-file", ""),
            ("json-array", Hb.PREFIX + "[];")
        })
        {
            yield return ScenarioBuilder.New("heartbeat/status-corrupt-" + name)
                .Run(Hb.Init())
                .Do("corrupt the state file", sb => sb.Write(Fx.HB_FILE, script))
                .Run(Hb.Cmd("status"));
        }
        foreach (var (name, edit) in new (string, Action<JsonObject>)[]
        {
            ("version-2", o => o["version"] = 2),
            ("zero-total-tasks", o => o["totalTasks"] = 0),
            ("zero-budget", o => o["timeBudgetMinutes"] = 0),
            ("zero-stale-seconds", o => o["staleAfterSeconds"] = 0),
            ("negative-tokens-used", o => o["tokensUsed"] = -1),
            ("bad-hook-state", o => o["hookState"] = "sleeping"),
            ("zero-token-budget", o => o["tokenBudget"] = 0),
            ("negative-usage-total", o => o["usageTotals"] = new JsonObject { ["s"] = -1 }),
            ("started-before-created", o => o["startedAt"] = "2000-01-01T00:00:00+00:00"),
            ("bound-session-with-control-char", o => o["boundSessionId"] = "a\tb"),
            ("unknown-extra-property-is-fine", o => o["extra"] = true),
            ("events-null", o => o["events"] = null)
        })
        {
            yield return ScenarioBuilder.New("heartbeat/status-invalid-state-" + name)
                .Run(Hb.Init())
                .Do("edit the recorded state", sb => Hb.Edit(sb, edit))
                .Run(Hb.Cmd("status"));
        }
        yield return ScenarioBuilder.New("heartbeat/status-linked-state-dir-refused")
            .Run(Hb.Init())
            .Do("swap the run dir for a junction", sb =>
            {
                Directory.Move(sb.Abs("project/run"), sb.Abs("project/moved"));
                sb.Junction("project/run", "project/moved");
            })
            .Run(Hb.Cmd("status"));

        // event
        foreach (var status in new[] { "started", "finished", "blocked", "failed" })
        {
            yield return ScenarioBuilder.New("heartbeat/event-" + status).Run(Hb.Init()).Run(Hb.Event("T1", status, "because")).Run(Hb.Cmd("status"));
        }
        yield return ScenarioBuilder.New("heartbeat/event-started-twice-keeps-first-start")
            .Run(Hb.Init())
            .Run(Hb.Event("T1", "started", "a"))
            .Do("remember the first start", sb => sb.Write("project/first.txt", Hb.StartedAt(sb)))
            .Run(Hb.Event("T2", "started", "b"))
            .Do("compare start times", sb => sb.Write("project/same.txt", Hb.StartedAt(sb) == sb.Read("project/first.txt") ? "startedAt unchanged" : "startedAt moved"));
        yield return ScenarioBuilder.New("heartbeat/event-bad-status").Run(Hb.Init()).Run(Hb.Event("T1", "done", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-status-case-sensitive").Run(Hb.Init()).Run(Hb.Event("T1", "Started", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-missing-task").Run(Hb.Init()).Run(Hb.Cmd("event", "--status", "started", "--reason", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-missing-status").Run(Hb.Init()).Run(Hb.Cmd("event", "--task", "T1", "--reason", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-missing-reason").Run(Hb.Init()).Run(Hb.Cmd("event", "--task", "T1", "--status", "started"));
        yield return ScenarioBuilder.New("heartbeat/event-blank-task").Run(Hb.Init()).Run(Hb.Event(" ", "started", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-task-128-ok").Run(Hb.Init()).Run(Hb.Event(new string('t', 128), "started", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-task-129-rejected").Run(Hb.Init()).Run(Hb.Event(new string('t', 129), "started", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-task-control-character").Run(Hb.Init()).Run(Hb.Event("a\u0001b", "started", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-blank-reason").Run(Hb.Init()).Run(Hb.Event("T1", "started", "   "));
        yield return ScenarioBuilder.New("heartbeat/event-reason-4096-ok").Run(Hb.Init()).Run(Hb.Event("T1", "started", new string('r', 4096)));
        yield return ScenarioBuilder.New("heartbeat/event-reason-4097-rejected").Run(Hb.Init()).Run(Hb.Event("T1", "started", new string('r', 4097)));
        yield return ScenarioBuilder.New("heartbeat/event-reason-with-newline-and-unicode-ok").Run(Hb.Init()).Run(Hb.Event("T1", "started", "line one\nline two \u00e9\u4e2d \"quoted\" <tag> & more"));
        yield return ScenarioBuilder.New("heartbeat/event-total-tasks-increase").Run(Hb.Init(tasks: "2")).Run(Hb.Event("T1", "started", "x", "--total-tasks", "5")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/event-total-tasks-equal-ok").Run(Hb.Init(tasks: "2")).Run(Hb.Event("T1", "started", "x", "--total-tasks", "2"));
        yield return ScenarioBuilder.New("heartbeat/event-total-tasks-decrease-rejected").Run(Hb.Init(tasks: "5")).Run(Hb.Event("T1", "started", "x", "--total-tasks", "2")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/event-total-tasks-zero").Run(Hb.Init()).Run(Hb.Event("T1", "started", "x", "--total-tasks", "0"));
        yield return ScenarioBuilder.New("heartbeat/event-validation-happens-before-state-read")
            .Run(Hb.Event("T1", "bogus", "x"));
        yield return ScenarioBuilder.New("heartbeat/event-on-corrupt-state")
            .Run(Hb.Init())
            .Do("corrupt", sb => sb.Write(Fx.HB_FILE, "nope"))
            .Run(Hb.Event("T1", "started", "x"));

        // bind
        yield return ScenarioBuilder.New("heartbeat/bind-first").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/bind-same-again-is-silent").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Bind("sess-1"));
        yield return ScenarioBuilder.New("heartbeat/bind-different-without-replace").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Bind("sess-2")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/bind-replace").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Bind("sess-2", "--replace")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/bind-replace-with-expected").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Bind("sess-2", "--replace", "--expected-session-id", "sess-1")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/bind-replace-with-wrong-expected").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Bind("sess-2", "--replace", "--expected-session-id", "other"));
        yield return ScenarioBuilder.New("heartbeat/bind-expected-without-replace").Run(Hb.Init()).Run(Hb.Bind("sess-1")).Run(Hb.Bind("sess-2", "--expected-session-id", "sess-1"));
        yield return ScenarioBuilder.New("heartbeat/bind-expected-invalid-id").Run(Hb.Init()).Run(Hb.Bind("sess-2", "--replace", "--expected-session-id", new string('x', 129)));
        yield return ScenarioBuilder.New("heartbeat/bind-expected-when-unbound-mismatches").Run(Hb.Init()).Run(Hb.Bind("sess-2", "--replace", "--expected-session-id", "sess-1"));
        yield return ScenarioBuilder.New("heartbeat/bind-replace-when-unbound-binds").Run(Hb.Init()).Run(Hb.Bind("sess-2", "--replace")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/bind-missing-session-id").Run(Hb.Init()).Run(Hb.Cmd("bind"));
        yield return ScenarioBuilder.New("heartbeat/bind-invalid-session-id").Run(Hb.Init()).Run(Hb.Bind("bad\tid"));
        yield return ScenarioBuilder.New("heartbeat/bind-session-id-129").Run(Hb.Init()).Run(Hb.Bind(new string('s', 129)));
        yield return ScenarioBuilder.New("heartbeat/bind-replace-resets-hook-state")
            .Run(Hb.Init())
            .Run(Hb.Bind("sess-1"))
            .RunIn("""{"session_id":"sess-1","hook_event_name":"Stop"}""", Hb.Cmd("hook"))
            .Run(Hb.Bind("sess-2", "--replace"))
            .Run(Hb.Cmd("status"));

        // hook
        yield return ScenarioBuilder.New("heartbeat/hook-unbound-records-probe").Run(Hb.Init()).RunIn("""{"session_id":"probe-1","hook_event_name":"PostToolUse"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-bound-posttooluse-activates").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-1","hook_event_name":"PostToolUse"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-bound-stop-stops").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-1","hook_event_name":"Stop"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-other-session-is-ignored").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-2","hook_event_name":"PostToolUse"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-alternate-camel-case-event-name").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-1","hookEventName":"Stop"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-alternate-event-name").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-1","event":"PostToolUse"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-first-valid-event-name-wins").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-1","hook_event_name":"Other","hookEventName":"Stop"}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-extra-properties-ignored").Run(Hb.Init()).Run(Hb.Bind("sess-1")).RunIn("""{"session_id":"sess-1","hook_event_name":"Stop","tool_name":"Bash","nested":{"a":[1,2]}}""", Hb.Cmd("hook")).Run(Hb.Cmd("status"));
        yield return ScenarioBuilder.New("heartbeat/hook-invalid-json").Run(Hb.Init()).RunIn("{", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-empty-stdin").Run(Hb.Init()).Run(Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-not-an-object").Run(Hb.Init()).RunIn("[1]", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-missing-session-id").Run(Hb.Init()).RunIn("""{"hook_event_name":"Stop"}""", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-session-id-not-a-string").Run(Hb.Init()).RunIn("""{"session_id":5,"hook_event_name":"Stop"}""", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-session-id-too-long").Run(Hb.Init()).RunIn("{\"session_id\":\"" + new string('s', 129) + "\",\"hook_event_name\":\"Stop\"}", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-invalid-event").Run(Hb.Init()).RunIn("""{"session_id":"s","hook_event_name":"PreToolUse"}""", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-missing-event").Run(Hb.Init()).RunIn("""{"session_id":"s"}""", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-event-not-a-string").Run(Hb.Init()).RunIn("""{"session_id":"s","hook_event_name":1}""", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-stdin-validated-before-state").RunIn("{", Hb.Cmd("hook"));
        yield return ScenarioBuilder.New("heartbeat/hook-with-bom-stdin").Run(Hb.Init()).RunIn("\uFEFF{\"session_id\":\"s\",\"hook_event_name\":\"Stop\"}", Hb.Cmd("hook"));

        // dashboard
        yield return ScenarioBuilder.New("heartbeat/dashboard-refresh-unchanged").Run(Hb.Init()).Run(Hb.Cmd("dashboard"));
        yield return ScenarioBuilder.New("heartbeat/dashboard-recreated-when-deleted").Run(Hb.Init()).Do("delete it", sb => sb.Delete("project/run/dashboard.html")).Run(Hb.Cmd("dashboard"));
        yield return ScenarioBuilder.New("heartbeat/dashboard-modified-is-preserved").Run(Hb.Init()).Do("user edits it", sb => sb.Append("project/run/dashboard.html", "user edit")).Run(Hb.Cmd("dashboard"));
        yield return ScenarioBuilder.New("heartbeat/dashboard-replaced-by-directory").Run(Hb.Init()).Do("replace with a directory", sb =>
        {
            sb.Delete("project/run/dashboard.html");
            sb.Mkdir("project/run/dashboard.html");
        }).Run(Hb.Cmd("dashboard"));
        yield return ScenarioBuilder.New("heartbeat/dashboard-hash-lost-with-unowned-file")
            .Run(Hb.Init())
            .Do("forget the dashboard hash", sb => Hb.Edit(sb, o => o["dashboardHash"] = null))
            .Run(Hb.Cmd("dashboard"));
        yield return ScenarioBuilder.New("heartbeat/dashboard-linked-file-refused")
            .Run(Hb.Init())
            .Do("replace the dashboard with a symlink", sb =>
            {
                sb.Write("project/target.html", "x");
                sb.Delete("project/run/dashboard.html");
                sb.FileSymlink("project/run/dashboard.html", "project/target.html");
            })
            .Run(Hb.Cmd("dashboard"));
    }

    static string[] UninitializedArgs(string verb, string dir = Fx.HB_DIR)
    {
        return verb switch
        {
            "event" => ["heartbeat", "event", "--dir", dir, "--task", "T1", "--status", "started", "--reason", "x"],
            "report" => ["heartbeat", "report", "--dir", dir, "--file", "{project}/snap.json", "--source", "s"],
            "usage" => ["heartbeat", "usage", "--dir", dir, "--source", "cursor-sdk", "--session-id", "s", "--tokens-used", "1"],
            "collect-claude" => ["heartbeat", "collect-claude", "--dir", dir, "--session-id", "s", "--port", "1"],
            "bind" => ["heartbeat", "bind", "--dir", dir, "--session-id", "s"],
            _ => ["heartbeat", verb, "--dir", dir]
        };
    }

    static string[] WithoutOption(string[] args, string option)
    {
        var index = Array.IndexOf(args, option);
        return [.. args[..index], .. args[(index + 2)..]];
    }

    static string[] ReplaceOption(string[] args, string option, string value)
    {
        var copy = (string[])args.Clone();
        copy[Array.IndexOf(copy, option) + 1] = value;
        return copy;
    }
}
