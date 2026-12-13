namespace Orchestrate.Parity;

// the harness checking itself: delta rules, hygiene of goldens, and the normalizer
public class HarnessTests
{
    static readonly Delta ReasonWording = new("D-TEST", "reason wording changed", hunk =>
        hunk.Golden.Count == 1 && hunk.Actual.Count == 1 && hunk.Golden[0].Contains("old wording", StringComparison.Ordinal) && hunk.Actual[0].Contains("new wording", StringComparison.Ordinal));

    const string GOLDEN = "a\nstderr: old wording\nb\nc";

    [Test]
    public async Task Identical_output_passes_without_declaring_anything()
    {
        var verdict = new DeltaJudge([]).Judge("s", [], GOLDEN, GOLDEN);
        await Assert.That(verdict.Passed).IsTrue();
    }

    [Test]
    public async Task Undeclared_difference_is_rejected_even_when_a_delta_would_match()
    {
        var verdict = new DeltaJudge([ReasonWording]).Judge("s", [], GOLDEN, "a\nstderr: new wording\nb\nc");
        await Assert.That(verdict.Passed).IsFalse();
        await Assert.That(verdict.Message).Contains("- stderr: old wording");
        await Assert.That(verdict.Message).Contains("+ stderr: new wording");
    }

    [Test]
    public async Task Declared_difference_inside_the_matcher_is_accepted_and_recorded_as_fired()
    {
        var verdict = new DeltaJudge([ReasonWording]).Judge("s", ["D-TEST"], GOLDEN, "a\nstderr: new wording\nb\nc");
        await Assert.That(verdict.Passed).IsTrue();
        await Assert.That(verdict.Fired).Contains("D-TEST");
    }

    [Test]
    public async Task Declared_delta_does_not_excuse_a_second_out_of_scope_difference()
    {
        var verdict = new DeltaJudge([ReasonWording]).Judge("s", ["D-TEST"], GOLDEN, "a\nstderr: new wording\nb\nCHANGED");
        await Assert.That(verdict.Passed).IsFalse();
        await Assert.That(verdict.Message).Contains("+ CHANGED");
    }

    [Test]
    public async Task Declared_delta_rejects_a_difference_its_matcher_does_not_accept()
    {
        var verdict = new DeltaJudge([ReasonWording]).Judge("s", ["D-TEST"], GOLDEN, "a\nstderr: something else\nb\nc");
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Declaring_a_delta_that_is_not_in_the_registry_fails()
    {
        var verdict = new DeltaJudge([ReasonWording]).Judge("s", ["D-NOPE"], GOLDEN, "a\nstderr: new wording\nb\nc");
        await Assert.That(verdict.Passed).IsFalse();
        await Assert.That(verdict.Message).Contains("unknown delta");
    }

    [Test]
    public async Task Another_scenarios_delta_does_not_apply()
    {
        var onlyForB = new Delta("D-B", "b only", hunk => hunk.ScenarioId == "b");
        var verdict = new DeltaJudge([onlyForB]).Judge("a", ["D-B"], GOLDEN, GOLDEN + "\nextra");
        await Assert.That(verdict.Passed).IsFalse();
    }

    // the real registry, judged against golden-shaped text, so a loose matcher shows up here
    static readonly DeltaJudge Real = new(Deltas.All);

    static string Step(int exit, string stdout, string stderr) =>
        $"== step 1: run\nargs: x\nexit: {exit}\n{stdout}\n{stderr}\ntree changes:\n  (none)";

    const string STDOUT_OLD = "stdout (eol=LF final-newline=yes):\n| old help";
    const string STDOUT_NEW = "stdout (eol=LF final-newline=yes):\n| new help\n| more help";
    const string STDOUT_NONE = "stdout: (empty)";
    const string STDERR_NONE = "stderr: (empty)";
    const string STDERR_UNKNOWN = "stderr (eol=CRLF final-newline=yes):\n| Error: Unknown command '--version'. Run orchestrate --help.";

    [Test]
    public async Task Help_text_accepts_a_change_confined_to_stdout()
    {
        var verdict = Real.Judge("s", [Deltas.HELP_TEXT], Step(0, STDOUT_OLD, STDERR_NONE), Step(0, STDOUT_NEW, STDERR_NONE));
        await Assert.That(verdict.Passed).IsTrue();
    }

    [Test]
    public async Task Help_text_rejects_an_exit_code_change()
    {
        var verdict = Real.Judge("s", [Deltas.HELP_TEXT], Step(2, STDOUT_NONE, STDERR_NONE), Step(0, STDOUT_NEW, STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Help_text_rejects_an_error_turning_into_help()
    {
        var verdict = Real.Judge("s", [Deltas.HELP_TEXT], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(0, STDOUT_NEW, STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Help_text_rejects_a_new_stderr_header()
    {
        var verdict = Real.Judge("s", [Deltas.HELP_TEXT], Step(0, STDOUT_OLD, STDERR_NONE), Step(0, STDOUT_OLD, "stderr (eol=LF final-newline=yes):\n| warning"));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Help_text_rejects_a_rewording_of_the_stderr_message_itself()
    {
        var verdict = Real.Judge("s", [Deltas.HELP_TEXT], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(2, STDOUT_NONE, STDERR_UNKNOWN.Replace("Unknown command", "No such command", StringComparison.Ordinal)));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Version_flag_accepts_the_version_line_and_nothing_else()
    {
        var verdict = Real.Judge("s", [Deltas.VERSION_FLAG], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(0, "stdout (eol=LF final-newline=yes):\n| 1.2.3 (win-x64)", STDERR_NONE));
        await Assert.That(verdict.Passed).IsTrue();
    }

    [Test]
    public async Task Version_flag_rejects_added_stderr_lines()
    {
        var verdict = Real.Judge("s", [Deltas.VERSION_FLAG], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(0, "stdout (eol=LF final-newline=yes):\n| 1.2.3 (win-x64)", "stderr (eol=LF final-newline=yes):\n| warning: something"));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Version_flag_rejects_a_malformed_version_line()
    {
        foreach (var line in new[] { "| 1.2 (win-x64)", "| 1.2.3", "| version 1.2.3 (win-x64)", "| 1.2.3 (WIN)" })
        {
            var verdict = Real.Judge("s", [Deltas.VERSION_FLAG], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(0, "stdout (eol=LF final-newline=yes):\n" + line, STDERR_NONE));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Version_flag_rejects_extra_stdout_lines()
    {
        var verdict = Real.Judge("s", [Deltas.VERSION_FLAG], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(0, "stdout (eol=LF final-newline=yes):\n| 1.2.3 (win-x64)\n| and more", STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Version_flag_rejects_a_failing_exit_code()
    {
        var verdict = Real.Judge("s", [Deltas.VERSION_FLAG], Step(2, STDOUT_NONE, STDERR_UNKNOWN), Step(2, "stdout (eol=LF final-newline=yes):\n| 1.2.3 (win-x64)", STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Crash_exit_code_accepts_one_crash_code_becoming_another()
    {
        var verdict = Real.Judge("s", [Deltas.CRASH_EXIT_CODE], Step(-1073741819, STDOUT_NONE, STDERR_NONE), Step(-6, STDOUT_NONE, STDERR_NONE));
        await Assert.That(verdict.Passed).IsTrue();
    }

    [Test]
    public async Task Crash_exit_code_rejects_a_golden_that_was_not_a_crash()
    {
        foreach (var (before, after) in new[] { (0, -1), (2, -1), (1, -6) })
        {
            var verdict = Real.Judge("s", [Deltas.CRASH_EXIT_CODE], Step(before, STDOUT_NONE, STDERR_NONE), Step(after, STDOUT_NONE, STDERR_NONE));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Crash_exit_code_rejects_a_crash_that_stopped_crashing()
    {
        foreach (var after in new[] { 0, 1, 2 })
        {
            var verdict = Real.Judge("s", [Deltas.CRASH_EXIT_CODE], Step(-1073741819, STDOUT_NONE, STDERR_NONE), Step(after, STDOUT_NONE, STDERR_NONE));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Crash_exit_code_rejects_a_hunk_that_changes_more_than_the_exit_line()
    {
        var verdict = Real.Judge("s", [Deltas.CRASH_EXIT_CODE], Step(-1073741819, STDOUT_NONE, STDERR_NONE), Step(-6, STDOUT_OLD, STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    static string Out(string line) => $"stdout (eol=CRLF final-newline=yes):\n| {line}";

    [Test]
    public async Task Summary_space_accepts_only_the_trailing_space_going_away()
    {
        foreach (var (before, after) in new[]
        {
            ("Install complete: 3 file change(s). ", "Install complete: 3 file change(s)."),
            ("Install complete: 0 file change(s) planned. ", "Install complete: 0 file change(s) planned."),
            ("Install complete: 1 file change(s). <CR>", "Install complete: 1 file change(s).<CR>"),
        })
        {
            var verdict = Real.Judge("s", [Deltas.SUMMARY_SPACE], Step(0, Out(before), STDERR_NONE), Step(0, Out(after), STDERR_NONE));
            await Assert.That(verdict.Passed).IsTrue();
            await Assert.That(verdict.Fired).Contains(Deltas.SUMMARY_SPACE);
        }
    }

    [Test]
    public async Task Summary_space_rejects_any_other_change_to_the_summary_line()
    {
        const string GOLDEN = "Install complete: 3 file change(s). ";
        foreach (var after in new[]
        {
            "Install complete: 4 file change(s).",
            "Install complete: 3 file change(s)",
            "Install complete: 3 file change(s). !",
            "Install finished: 3 file change(s).",
            " Install complete: 3 file change(s).",
            "Install complete: 3 file change(s)  ",
            "Install complete: 3 file change(s). <CR>",
        })
        {
            var verdict = Real.Judge("s", [Deltas.SUMMARY_SPACE], Step(0, Out(GOLDEN), STDERR_NONE), Step(0, Out(after), STDERR_NONE));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Summary_space_rejects_trailing_space_removed_from_any_other_line()
    {
        var verdict = Real.Judge("s", [Deltas.SUMMARY_SPACE], Step(0, Out("CREATE a "), STDERR_NONE), Step(0, Out("CREATE a"), STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Summary_space_rejects_the_same_line_on_stderr()
    {
        var golden = Step(0, STDOUT_NONE, "stderr (eol=CRLF final-newline=yes):\n| Install complete: 3 file change(s). ");
        var actual = Step(0, STDOUT_NONE, "stderr (eol=CRLF final-newline=yes):\n| Install complete: 3 file change(s).");
        await Assert.That(Real.Judge("s", [Deltas.SUMMARY_SPACE], golden, actual).Passed).IsFalse();
    }

    static string Err(string line) => $"stderr (eol=CRLF final-newline=yes):\n| {line}";

    [Test]
    public async Task Tools_value_accepts_a_dash_word_that_was_taken_as_the_value()
    {
        foreach (var word in new[] { "--dry-run", "-x", "-" })
        {
            var verdict = Real.Judge("s", [Deltas.TOOLS_VALUE], Step(2, STDOUT_NONE, Err($"Error: Unknown tool '{word}'. Use codex, claude, cursor, or all.")), Step(2, STDOUT_NONE, Err("Error: --tools requires a value.")));
            await Assert.That(verdict.Passed).IsTrue();
        }
    }

    [Test]
    public async Task Tools_value_rejects_an_unknown_tool_that_does_not_start_with_a_dash()
    {
        var verdict = Real.Judge("s", [Deltas.TOOLS_VALUE], Step(2, STDOUT_NONE, Err("Error: Unknown tool 'bogus'. Use codex, claude, cursor, or all.")), Step(2, STDOUT_NONE, Err("Error: --tools requires a value.")));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Tools_value_rejects_any_other_new_message_or_a_changed_exit_code()
    {
        const string OLD = "Error: Unknown tool '--dry-run'. Use codex, claude, cursor, or all.";
        await Assert.That(Real.Judge("s", [Deltas.TOOLS_VALUE], Step(2, STDOUT_NONE, Err(OLD)), Step(2, STDOUT_NONE, Err("Error: --tools requires a value. "))).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.TOOLS_VALUE], Step(2, STDOUT_NONE, Err(OLD)), Step(2, STDOUT_NONE, Err("Error: --tool requires a value."))).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.TOOLS_VALUE], Step(2, STDOUT_NONE, Err(OLD)), Step(0, STDOUT_NONE, Err("Error: --tools requires a value."))).Passed).IsFalse();
    }

    const string HELP_ARGS = "install --dry-run --help";
    const string USAGE_STDOUT = "stdout (eol=LF final-newline=yes):\n| Usage: orchestrate install [options]\n|\n| Install the workflow.";

    [Test]
    public async Task Help_anywhere_accepts_each_rejection_a_help_word_used_to_cause()
    {
        foreach (var error in new[]
        {
            "Error: Unknown option '--help'.",
            "Error: Unknown option '-h'.",
            "Error: Unknown models option '--help'.",
            "Error: Unknown models option '-h'.",
            "Error: --help requires a value.",
            "Error: Unexpected argument '-h'.",
            "Error: --tool requires a value.",
            "Error: --config requires a value.",
            "Error: --tool must be codex or claude.",
            "Error: Could not find file '<PROJECT>\\-h'.",
        })
        {
            var verdict = Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 2, STDOUT_NONE, Err(error)), StepArgs(HELP_ARGS, 0, USAGE_STDOUT, STDERR_NONE));
            await Assert.That(verdict.Passed).IsTrue();
            await Assert.That(verdict.Fired).Contains(Deltas.HELP_ANYWHERE);
        }
    }

    [Test]
    public async Task Help_anywhere_rejects_any_other_error_turning_into_help()
    {
        foreach (var error in new[]
        {
            "Error: Unknown option '--bogus'.",
            "Error: Unknown option 'extra'.",
            "Error: Unknown models option '--tool'.",
            "Error: --dir requires a value.",
            "Error: Unknown tool 'bogus'. Use codex, claude, cursor, or all.",
            "Error: Unknown option '--help'. ",
        })
        {
            var verdict = Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 2, STDOUT_NONE, Err(error)), StepArgs(HELP_ARGS, 0, USAGE_STDOUT, STDERR_NONE));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Help_anywhere_rejects_a_success_that_changed_into_help()
    {
        var verdict = Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 0, "stdout (eol=LF final-newline=yes):\n| fine", STDERR_NONE), StepArgs(HELP_ARGS, 0, USAGE_STDOUT, STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Help_anywhere_rejects_a_new_outcome_that_is_not_plain_help()
    {
        const string REJECTED = "Error: Unknown option '--help'.";
        await Assert.That(Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 2, STDOUT_NONE, Err(REJECTED)), StepArgs(HELP_ARGS, 2, USAGE_STDOUT, STDERR_NONE)).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 2, STDOUT_NONE, Err(REJECTED)), StepArgs(HELP_ARGS, 0, USAGE_STDOUT, "stderr (eol=LF final-newline=yes):\n| warning")).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 2, STDOUT_NONE, Err(REJECTED)), StepArgs(HELP_ARGS, 0, "stdout (eol=LF final-newline=yes):\n| not usage text", STDERR_NONE)).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(HELP_ARGS, 2, STDOUT_NONE, Err(REJECTED)), StepArgs(HELP_ARGS, 0, STDOUT_NONE, STDERR_NONE)).Passed).IsFalse();
    }

    [Test]
    public async Task Help_anywhere_rejects_it_when_the_command_line_has_no_help_word()
    {
        foreach (var args in new[] { "install --dry-run", "models inspect --tool", "status", "install --tools --dry-run" })
        {
            var verdict = Real.Judge("s", [Deltas.HELP_ANYWHERE], StepArgs(args, 2, STDOUT_NONE, Err("Error: --tool requires a value.")), StepArgs(args, 0, USAGE_STDOUT, STDERR_NONE));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    static string UnknownOption(string flag) => Err($"Error: Unknown option '{flag}'.");

    static string StepArgs(string args, int exit, string stdout, string stderr, string tree = "tree changes:\n  (none)") =>
        $"== step 1: run\nargs: {args}\nexit: {exit}\n{stdout}\n{stderr}\n{tree}";

    const string FINE_STDOUT = "stdout (eol=CRLF final-newline=yes):\n| fine";

    [Test]
    public async Task Strict_flags_accepts_a_run_that_now_stops_at_the_first_flag_it_does_not_use()
    {
        foreach (var (args, flag) in new[]
        {
            ("install --tools codex --apply", "--apply"),
            ("install --tools claude --dry-run --backup --apply", "--apply"),
            ("install --print --apply", "--print"),
            ("uninstall --backup", "--backup"),
            ("init-project --tools codex --dry-run", "--dry-run"),
            ("cursor-rules --tools codex", "--tools"),
            ("cursor-rules --tools=codex --print", "--tools=codex"),
            ("update --dry-run --backup", "--backup"),
            ("status --tools x", "--tools"),
            ("DOCTOR --dry-run", "--dry-run"),
        })
        {
            var verdict = Real.Judge("s", [Deltas.STRICT_FLAGS], StepArgs(args, 0, FINE_STDOUT, STDERR_NONE), StepArgs(args, 2, STDOUT_NONE, UnknownOption(flag)));
            await Assert.That(verdict.Passed).IsTrue();
            await Assert.That(verdict.Fired).Contains(Deltas.STRICT_FLAGS);
        }
    }

    [Test]
    public async Task Strict_flags_rejects_a_flag_the_command_does_accept_being_reported()
    {
        // the regression the matcher must not forgive: the command started rejecting --tools, which install reads
        const string ARGS = "install --tools claude --dry-run --backup --apply";
        foreach (var flag in new[] { "--tools", "--dry-run", "--backup", "--print" })
        {
            var verdict = Real.Judge("s", [Deltas.STRICT_FLAGS], StepArgs(ARGS, 0, FINE_STDOUT, STDERR_NONE), StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption(flag)));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Strict_flags_rejects_a_flag_that_is_not_the_first_one_the_command_does_not_use()
    {
        const string ARGS = "status --print --apply";
        var verdict = Real.Judge("s", [Deltas.STRICT_FLAGS], StepArgs(ARGS, 0, FINE_STDOUT, STDERR_NONE), StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--apply")));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_rejects_a_rejection_when_the_command_line_has_no_unused_flag()
    {
        foreach (var args in new[] { "install --tools codex --dry-run", "status", "cursor-rules --print", "install --tools --dry-run" })
        {
            var verdict = Real.Judge("s", [Deltas.STRICT_FLAGS], StepArgs(args, 0, FINE_STDOUT, STDERR_NONE), StepArgs(args, 2, STDOUT_NONE, UnknownOption("--apply")));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Strict_flags_accepts_a_failing_run_whose_error_is_now_the_unused_flag_and_only_that_flag()
    {
        const string ARGS = "install --tools bogus --apply";
        var golden = StepArgs(ARGS, 2, STDOUT_NONE, Err("Error: Unknown tool 'bogus'. Use codex, claude, cursor, or all."));
        await Assert.That(Real.Judge("s", [Deltas.STRICT_FLAGS], golden, StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--apply"))).Passed).IsTrue();
        await Assert.That(Real.Judge("s", [Deltas.STRICT_FLAGS], golden, StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--print"))).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.STRICT_FLAGS], golden, StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--tools"))).Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_rejects_an_unknown_option_that_is_not_one_of_the_config_flags()
    {
        foreach (var word in new[] { "--bogus", "extra", "--help", "-h", "--version", "--tool", "--dry-run=1", "--Apply", "-t" })
        {
            var verdict = Real.Judge("s", [Deltas.STRICT_FLAGS], StepArgs("status " + word, 0, FINE_STDOUT, STDERR_NONE), StepArgs("status " + word, 2, STDOUT_NONE, UnknownOption(word)));
            await Assert.That(verdict.Passed).IsFalse();
        }
    }

    [Test]
    public async Task Strict_flags_rejects_a_different_exit_code_or_extra_output_for_the_rejection()
    {
        const string ARGS = "status --apply";
        var golden = StepArgs(ARGS, 0, FINE_STDOUT, STDERR_NONE);
        await Assert.That(Real.Judge("s", [Deltas.STRICT_FLAGS], golden, StepArgs(ARGS, 1, STDOUT_NONE, UnknownOption("--apply"))).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.STRICT_FLAGS], golden, StepArgs(ARGS, 2, "stdout (eol=CRLF final-newline=yes):\n| partial", UnknownOption("--apply"))).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.STRICT_FLAGS], golden, StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--apply") + "\n| second line")).Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_rejects_a_success_that_changes_without_becoming_the_rejection()
    {
        const string ARGS = "status --apply";
        var verdict = Real.Judge("s", [Deltas.STRICT_FLAGS], StepArgs(ARGS, 0, FINE_STDOUT, STDERR_NONE), StepArgs(ARGS, 0, "stdout (eol=CRLF final-newline=yes):\n| other", STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    const string WRITING_SCENARIO = "init-project/backup-flag-is-ignored";
    const string WRITE_ARGS = "init-project --tools claude --apply --backup";
    const string WRITE_GOLDEN = "  + project/CLAUDE.md  F size=492 sha256=ab\n\n== final tree\nproject/CLAUDE.md  F size=492 sha256=ab\n    content (eol=LF final-newline=yes):\n    | # Repository instructions";
    const string WRITE_ACTUAL = "  (none)\n\n== final tree\nproject  D (empty directory)";

    static Verdict Tree(string scenario, string args, string goldenTree, string actualTree, string goldenSeed = "== seed\n  + project  D (empty directory)\n\n") =>
        Real.Judge(scenario, [Deltas.STRICT_FLAGS], goldenSeed + StepArgs(args, 2, STDOUT_NONE, UnknownOption("--backup"), "tree changes:\n" + goldenTree), goldenSeed + StepArgs(args, 2, STDOUT_NONE, UnknownOption("--backup"), "tree changes:\n" + actualTree));

    [Test]
    public async Task Strict_flags_accepts_the_files_the_rejected_run_no_longer_writes()
    {
        var verdict = Tree(WRITING_SCENARIO, WRITE_ARGS, WRITE_GOLDEN, WRITE_ACTUAL);
        await Assert.That(verdict.Passed).IsTrue();
        await Assert.That(verdict.Fired).Contains(Deltas.STRICT_FLAGS);
    }

    [Test]
    public async Task Strict_flags_rejects_a_changed_tree_in_a_scenario_that_is_not_one_of_the_named_ones()
    {
        await Assert.That(Tree("init-project/never-writes-state-or-home", WRITE_ARGS, WRITE_GOLDEN, WRITE_ACTUAL).Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_rejects_a_tree_change_when_the_command_line_has_no_unused_flag()
    {
        await Assert.That(Tree(WRITING_SCENARIO, "init-project --tools claude --apply", WRITE_GOLDEN, WRITE_ACTUAL).Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_rejects_tree_lines_that_are_new_rather_than_missing()
    {
        // only what the old run wrote may disappear. a file the golden never had must not appear
        const string ACTUAL_WITH_NEW_FILE = "  + project/stray.txt  F size=1 sha256=cd\n\n== final tree\nproject/stray.txt  F size=1 sha256=cd\n    content (eol=none final-newline=no):\n    | x";
        await Assert.That(Tree(WRITING_SCENARIO, WRITE_ARGS, WRITE_GOLDEN, ACTUAL_WITH_NEW_FILE).Passed).IsFalse();
        await Assert.That(Tree(WRITING_SCENARIO, WRITE_ARGS, WRITE_GOLDEN, WRITE_ACTUAL + "\nhome/x  F size=1 sha256=cd").Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_accepts_files_that_stay_because_the_old_run_would_have_removed_them()
    {
        const string ARGS = "uninstall --tools claude --backup";
        const string SEED = "== step 0\ntree changes:\n  + home/.claude/CLAUDE.md  F size=9 sha256=aa\n\n";
        const string GOLDEN_TREE = "  - home/.claude/CLAUDE.md\n\n== final tree\nhome  D (empty directory)";
        const string ACTUAL_TREE = "  (none)\n\n== final tree\nhome/.claude/CLAUDE.md  F size=9 sha256=aa\n    content (eol=LF final-newline=yes):\n    | text";
        await Assert.That(Tree("uninstall/extra-flags-accepted-and-ignored", ARGS, GOLDEN_TREE, ACTUAL_TREE, SEED).Passed).IsTrue();
        await Assert.That(Tree("uninstall/extra-flags-accepted-and-ignored", ARGS, GOLDEN_TREE, ACTUAL_TREE.Replace("size=9", "size=8", StringComparison.Ordinal), SEED).Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_accepts_changed_state_file_content_but_not_another_files()
    {
        const string ARGS = "uninstall --tools claude --backup";
        static string Golden(string entry) => $"== final tree\n{entry}  F normalized-sha256=ab\n    content (eol=CRLF final-newline=no):\n    | {{\n    |   \"Files\": {{}}\n    | }}";
        static string Actual(string entry) => $"== final tree\n{entry}  F normalized-sha256=ab\n    content (eol=CRLF final-newline=no):\n    | {{\n    |   \"Files\": {{ \"a\": \"b\" }}\n    | }}";
        var state = Real.Judge("uninstall/extra-flags-accepted-and-ignored", [Deltas.STRICT_FLAGS], StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--backup"), Golden("state/state.json")), StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--backup"), Actual("state/state.json")));
        var other = Real.Judge("uninstall/extra-flags-accepted-and-ignored", [Deltas.STRICT_FLAGS], StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--backup"), Golden("home/.claude/CLAUDE.md")), StepArgs(ARGS, 2, STDOUT_NONE, UnknownOption("--backup"), Actual("home/.claude/CLAUDE.md")));
        await Assert.That(state.Passed).IsTrue();
        await Assert.That(other.Passed).IsFalse();
    }

    [Test]
    public async Task Strict_flags_rejects_a_tree_difference_that_is_not_a_tree_line()
    {
        var verdict = Tree(WRITING_SCENARIO, WRITE_ARGS, WRITE_GOLDEN + "\nstderr: (empty)", WRITE_ACTUAL + "\nstderr: something");
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task The_scenarios_named_for_rejected_writes_exist_and_declare_the_delta()
    {
        var scenarios = AllScenarios.Get().ToDictionary(s => s.Id, StringComparer.Ordinal);
        foreach (var id in Deltas.RejectedWriteScenarioIds)
        {
            await Assert.That(scenarios.ContainsKey(id)).IsTrue();
            await Assert.That(scenarios[id].Deltas).Contains(Deltas.STRICT_FLAGS);
        }
    }

    static string Unknown(string typed, string? suggestion = null) =>
        Err($"Error: Unknown command '{typed}'. {(suggestion is null ? "" : $"Did you mean '{suggestion}'? ")}Run orchestrate --help.");

    static Verdict Judged(string golden, string actual) =>
        Real.Judge("s", [Deltas.UNKNOWN_COMMAND], Step(2, STDOUT_NONE, golden), Step(2, STDOUT_NONE, actual));

    [Test]
    public async Task Unknown_command_accepts_the_name_echoed_as_typed()
    {
        var verdict = Judged(Unknown("bogus"), Unknown("BOGUS"));
        await Assert.That(verdict.Passed).IsTrue();
        await Assert.That(verdict.Fired).Contains(Deltas.UNKNOWN_COMMAND);
    }

    [Test]
    public async Task Unknown_command_accepts_the_command_error_replacing_the_first_flag_error()
    {
        foreach (var flagError in new[] { "Error: Unknown option '--bad'.", "Error: --tools requires a value.", "Error: Unknown option 'x'." })
        {
            await Assert.That(Judged(Err(flagError), Unknown("frobnicate")).Passed).IsTrue();
        }
    }

    [Test]
    public async Task Unknown_command_accepts_the_suggestion_only_when_a_command_is_within_two_edits()
    {
        await Assert.That(Judged(Unknown("instal"), Unknown("instal", "install")).Passed).IsTrue();
        await Assert.That(Judged(Unknown("hlep"), Unknown("HLEP", "help")).Passed).IsTrue();
        await Assert.That(Judged(Unknown("unistall"), Unknown("unistall", "uninstall")).Passed).IsTrue();
        await Assert.That(Judged(Unknown("tall"), Unknown("TALL")).Passed).IsTrue();
    }

    [Test]
    public async Task Unknown_command_rejects_a_suggestion_that_is_missing_wrong_or_too_far()
    {
        await Assert.That(Judged(Unknown("instal"), Unknown("INSTAL")).Passed).IsFalse();
        await Assert.That(Judged(Unknown("instal"), Unknown("instal", "uninstall")).Passed).IsFalse();
        await Assert.That(Judged(Unknown("tall"), Unknown("TALL", "install")).Passed).IsFalse();
        await Assert.That(Judged(Unknown("bogus"), Unknown("bogus", "models")).Passed).IsFalse();
    }

    [Test]
    public async Task Unknown_command_rejects_a_name_that_is_not_the_one_typed()
    {
        await Assert.That(Judged(Unknown("bogus"), Unknown("other")).Passed).IsFalse();
        await Assert.That(Judged(Unknown("bogus"), Unknown("Bogus ")).Passed).IsFalse();
    }

    [Test]
    public async Task Unknown_command_rejects_it_replacing_an_error_that_is_not_about_flags()
    {
        await Assert.That(Judged(Err("Error: Unknown tool 'x'. Use codex, claude, cursor, or all."), Unknown("frobnicate")).Passed).IsFalse();
        await Assert.That(Judged(Err("Error: Unknown heartbeat action 'x'."), Unknown("frobnicate")).Passed).IsFalse();
    }

    [Test]
    public async Task Unknown_command_rejects_a_command_that_does_route()
    {
        await Assert.That(Judged(Err("Error: Unknown option '--bad'."), Unknown("status")).Passed).IsFalse();
        await Assert.That(Judged(Err("Error: Unknown option '--bad'."), Unknown("INSTALL")).Passed).IsFalse();
        await Assert.That(Judged(Err("Error: Unknown option '--bad'."), Unknown("heartbeat")).Passed).IsFalse();
    }

    [Test]
    public async Task Unknown_command_rejects_other_streams_exit_codes_and_extra_lines()
    {
        await Assert.That(Real.Judge("s", [Deltas.UNKNOWN_COMMAND], Step(2, STDOUT_NONE, Unknown("bogus")), Step(0, STDOUT_NONE, Unknown("BOGUS"))).Passed).IsFalse();
        await Assert.That(Real.Judge("s", [Deltas.UNKNOWN_COMMAND], Step(2, STDOUT_NONE, Unknown("bogus")), Step(2, "stdout (eol=CRLF final-newline=yes):\n" + Unknown("BOGUS").Split('\n')[1], STDERR_NONE)).Passed).IsFalse();
        await Assert.That(Judged(Unknown("bogus"), Unknown("BOGUS") + "\n| second").Passed).IsFalse();
    }

    static readonly string Profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    const string DEFAULT_STATE = @"<APPDATA>\local\agent-harness\state.json";

    static Verdict EmptyEnv(string golden, string actual) =>
        Real.Judge("s", [Deltas.EMPTY_ENV], Step(0, Out(golden), STDERR_NONE), Step(0, Out(actual), STDERR_NONE));

    [Test]
    public async Task Empty_env_accepts_exactly_the_default_location()
    {
        foreach (var (before, after) in new[]
        {
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 0 CLI-owned file(s) tracked at {Path.Combine(Profile, ".codex")}"),
            ("Claude: 0 CLI-owned file(s) tracked at .claude", $"Claude: 0 CLI-owned file(s) tracked at {Path.Combine(Profile, ".claude")}"),
            ("Home: ", $"Home: {Profile}"),
            ("State file: state.json", $"State file: {DEFAULT_STATE}"),
            ("State: state.json", $"State: {DEFAULT_STATE}"),
        })
        {
            var verdict = EmptyEnv(before, after);
            await Assert.That(verdict.Passed).IsTrue();
            await Assert.That(verdict.Fired).Contains(Deltas.EMPTY_ENV);
        }
    }

    [Test]
    public async Task Empty_env_rejects_any_other_absolute_path()
    {
        var elsewhere = OperatingSystem.IsWindows() ? @"C:\Users\somebody-else" : "/home/somebody-else";
        foreach (var (before, after) in new[]
        {
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 0 CLI-owned file(s) tracked at {Path.Combine(elsewhere, ".codex")}"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 0 CLI-owned file(s) tracked at {Path.Combine(Profile, ".claude")}"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 0 CLI-owned file(s) tracked at {Profile}.codex"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 0 CLI-owned file(s) tracked at {Path.Combine(Profile, "sub", ".codex")}"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 0 CLI-owned file(s) tracked at {Path.Combine(Profile, ".codex")} and more"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", $"Codex: 3 CLI-owned file(s) tracked at {Path.Combine(Profile, ".codex")}"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", @"Codex: 0 CLI-owned file(s) tracked at <PROJECT>\.codex"),
            ("Codex: 0 CLI-owned file(s) tracked at .codex", @"Codex: 0 CLI-owned file(s) tracked at sub\.codex"),
            ("State file: state.json", @"State file: C:\Users\me\AppData\Local\agent-harness\state.json"),
            ("State file: state.json", @"State file: <APPDATA>\local\other\state.json"),
            ("State file: state.json", @"State file: <STATE>\state.json"),
            ("State file: state.json", @"State file: <APPDATA>\local\agent-harness\state.jsonx"),
            ("Home: ", $"Home: {elsewhere}"),
            ("Home: ", "Home: relative"),
            ("Home: ", "Home: ."),
            ("Home: ", "Home: <HOME>"),
        })
        {
            await Assert.That(EmptyEnv(before, after).Passed).IsFalse();
        }
    }

    [Test]
    public async Task Empty_env_rejects_it_on_stderr_and_with_a_different_number_of_lines()
    {
        var onStderr = Real.Judge("s", [Deltas.EMPTY_ENV], Step(0, STDOUT_NONE, Err("Home: ")), Step(0, STDOUT_NONE, Err(@"Home: C:\Users\me")));
        await Assert.That(onStderr.Passed).IsFalse();

        var extraLine = Real.Judge("s", [Deltas.EMPTY_ENV], Step(0, Out("Home: "), STDERR_NONE), Step(0, Out(@"Home: C:\Users\me" + "\n| extra"), STDERR_NONE));
        await Assert.That(extraLine.Passed).IsFalse();
    }

    const string NON_ASCII = Utf8Scenarios.NON_ASCII;
    const string MANGLED = Utf8Scenarios.LEGACY_MANGLED;
    const string DASH_OLD = "establish root cause before editing, and recommend-or when requested, apply-the";
    const string DASH_NEW = "establish root cause before editing, and recommend—or when requested, apply—the";

    static Verdict Utf8(string golden, string actual, string scenario = "utf8/doctor-with-a-non-ascii-home") =>
        Real.Judge(scenario, [Deltas.UTF8_OUTPUT], Step(0, Out(golden), STDERR_NONE), Step(0, Out(actual), STDERR_NONE));

    [Test]
    public async Task Utf8_output_accepts_the_lost_characters_coming_back_exactly()
    {
        foreach (var (before, after) in new[]
        {
            ($"<PROJECT>\\run-{MANGLED}\\heartbeat.js", $"<PROJECT>\\run-{NON_ASCII}\\heartbeat.js"),
            ($"Home: <HOME>/{MANGLED}", $"Home: <HOME>/{NON_ASCII}"),
            ($"Error: State file is invalid JSON: <STATE>/{MANGLED}\\state.json. Move it aside", $"Error: State file is invalid JSON: <STATE>/{NON_ASCII}\\state.json. Move it aside"),
        })
        {
            var verdict = Utf8(before, after);
            await Assert.That(verdict.Passed).IsTrue();
            await Assert.That(verdict.Fired).Contains(Deltas.UTF8_OUTPUT);
        }
    }

    [Test]
    public async Task Utf8_output_rejects_mojibake_and_any_other_text_for_the_lost_characters()
    {
        foreach (var after in new[]
        {
            "Home: <HOME>/Ã©æ—¥æœ¬",
            "Home: <HOME>/é日",
            "Home: <HOME>/é日本本",
            "Home: <HOME>/e日本",
            "Home: <HOME>/é??",
            "Home: <HOME>/",
            "Home: <HOME>/x",
            $"Home: <HOME>/{NON_ASCII} ",
            $"Home:<HOME>/{NON_ASCII}",
        })
        {
            await Assert.That(Utf8($"Home: <HOME>/{MANGLED}", after).Passed).IsFalse();
        }
    }

    [Test]
    public async Task Utf8_output_rejects_a_change_to_the_ascii_around_the_characters()
    {
        foreach (var (before, after) in new[]
        {
            ($"Home: <HOME>/{MANGLED}", $"Home: <HOMES>/{NON_ASCII}"),
            ($"run-{MANGLED}\\heartbeat.js", $"run-{NON_ASCII}\\other.js"),
            ("Error: x", "Error: yé"),
        })
        {
            await Assert.That(Utf8(before, after).Passed).IsFalse();
        }
    }

    [Test]
    public async Task Utf8_output_accepts_the_two_dashes_of_the_cursor_rules_and_nothing_else()
    {
        await Assert.That(Utf8(DASH_OLD, DASH_NEW, "cli/cursor-rules-print").Passed).IsTrue();

        // any other hyphen turning into a dash, in the rules or anywhere else, is a regression
        await Assert.That(Utf8(DASH_OLD, DASH_NEW.Replace("apply—the", "apply-the", StringComparison.Ordinal), "cli/cursor-rules-print").Passed).IsFalse();
        await Assert.That(Utf8(DASH_OLD, DASH_NEW.Replace("recommend—or", "recommend-or", StringComparison.Ordinal), "cli/cursor-rules-print").Passed).IsFalse();
        await Assert.That(Utf8(DASH_OLD, DASH_NEW.Replace("before", "be—fore", StringComparison.Ordinal), "cli/cursor-rules-print").Passed).IsFalse();
        await Assert.That(Utf8("| a-b", "| a—b", "cli/cursor-rules-print").Passed).IsFalse();
        await Assert.That(Utf8("| a-b", "| a–b", "cli/cursor-rules-print").Passed).IsFalse();
        await Assert.That(Utf8(DASH_OLD, DASH_NEW, "install/fresh-codex").Passed).IsFalse();
    }

    [Test]
    public async Task Utf8_output_rejects_a_different_number_of_lines()
    {
        var verdict = Real.Judge("utf8/doctor-with-a-non-ascii-home", [Deltas.UTF8_OUTPUT], Step(0, Out($"a {MANGLED}"), STDERR_NONE), Step(0, Out($"a {NON_ASCII}\n| b"), STDERR_NONE));
        await Assert.That(verdict.Passed).IsFalse();
    }

    [Test]
    public async Task Line_diff_groups_adjacent_changes_into_one_hunk()
    {
        var hunks = LineDiff.Hunks("s", ["a", "b", "c", "d", "e"], ["a", "X", "Y", "d", "e", "f"]);
        await Assert.That(hunks.Count).IsEqualTo(2);
        await Assert.That(hunks[0].Golden).IsEquivalentTo(new[] { "b", "c" });
        await Assert.That(hunks[0].Actual).IsEquivalentTo(new[] { "X", "Y" });
        await Assert.That(hunks[1].Actual).IsEquivalentTo(new[] { "f" });
    }

    [Test]
    public async Task Scenario_ids_are_unique_and_path_safe()
    {
        var ids = AllScenarios.Get().Select(s => s.Id).ToArray();
        await Assert.That(ids.Distinct(StringComparer.OrdinalIgnoreCase).Count()).IsEqualTo(ids.Length);
        await Assert.That(ids.All(id => System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9-]+(/[A-Za-z0-9-]+)+$"))).IsTrue();
    }

    [Test]
    public async Task Every_declared_delta_exists_in_the_registry()
    {
        var known = Deltas.All.Select(d => d.Id).ToHashSet(StringComparer.Ordinal);
        var unknown = AllScenarios.Get().SelectMany(s => s.Deltas.Select(d => (s.Id, d))).Where(x => !known.Contains(x.d)).ToArray();
        await Assert.That(unknown.Length).IsEqualTo(0);
    }

    [Test]
    public async Task Goldens_on_disk_belong_to_a_scenario()
    {
        if (GoldenStore.RecordMode)
        {
            return;
        }
        var scenarioIds = AllScenarios.Get().Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var orphans = GoldenStore.AllIds().Where(id => !scenarioIds.Contains(id)).ToArray();
        await Assert.That(orphans).IsEmpty();
    }

    [Test]
    public async Task Registry_ids_are_unique_and_described()
    {
        await Assert.That(Deltas.All.Select(d => d.Id).Distinct(StringComparer.Ordinal).Count()).IsEqualTo(Deltas.All.Count);
        await Assert.That(Deltas.All.All(d => !string.IsNullOrWhiteSpace(d.Description))).IsTrue();
    }

    [Test]
    public async Task Normalizer_hides_only_the_named_noise()
    {
        using var sandbox = Sandbox.Create();
        var normalizer = new Normalizer(sandbox);
        var text = $"{sandbox.HomeDir.ToUpperInvariant()}\\x {sandbox.StateDir.Replace("\\", "\\\\", StringComparison.Ordinal)} " +
            "a.backup.20260102030405 2026-01-02T03:04:05.1234567+00:00 \"elapsedSeconds\":42 and untouched 12345 text";
        var result = normalizer.Apply(text);
        await Assert.That(result).IsEqualTo("<HOME>\\x <STATE> a.backup.<STAMP> <TIMESTAMP> \"elapsedSeconds\":<ELAPSED> and untouched 12345 text");
        await Assert.That(Normalizer.RuleNames.Count).IsEqualTo(5);
    }
}

// runs after the suite so the ledger is complete
[DependsOn(typeof(ParityTests))]
public class DeltaLedgerTests
{
    [Test]
    public async Task Every_registered_delta_fired_at_least_once()
    {
        // the legacy run proves the goldens, so nothing differs and nothing fires there
        if (GoldenStore.RecordMode || Environment.GetEnvironmentVariable("ORCHESTRA_PARITY_EXPECT_DELTAS") != "1")
        {
            return;
        }
        var silent = Deltas.All.Select(d => d.Id).Except(DeltaLedger.Fired, StringComparer.Ordinal).ToArray();
        await Assert.That(silent).IsEmpty();
    }
}
