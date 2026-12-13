using System.Collections.Concurrent;

namespace Orchestrate.Parity;

// each entry is one approved behavior change of the rebuild, with a matcher that accepts only that change.
// a scenario opts in with .Expect(id); anything else that differs fails
public static partial class Deltas
{
    public const string HELP_TEXT = "help-text";
    public const string VERSION_FLAG = "version-flag";
    public const string CRASH_EXIT_CODE = "crash-exit-code";
    public const string SUMMARY_SPACE = "summary-space";
    public const string TOOLS_VALUE = "tools-value";
    public const string HELP_ANYWHERE = "help-anywhere";
    public const string STRICT_FLAGS = "strict-flags";
    public const string UNKNOWN_COMMAND = "unknown-command";
    public const string EMPTY_ENV = "empty-env";
    public const string UTF8_OUTPUT = "utf8-output";

    public static readonly IReadOnlyList<Delta> All =
    [
        new(HELP_TEXT, "help requests print the new per-command help; only stdout text changes, exit code and stderr do not",
            hunk => IsStdoutOnly(hunk.StartSection, hunk.Golden) && IsStdoutOnly(hunk.StartSection, hunk.Actual)),
        new(VERSION_FLAG, "--version prints '<version> (<rid>)' and exits 0 instead of 'Unknown command'",
            hunk => hunk.Golden.Any(line => line.Contains("Unknown command '--version'", StringComparison.Ordinal))
                && hunk.Actual.Contains("exit: 0")
                && hunk.Actual.Contains("stderr: (empty)")
                && hunk.Actual.Count(line => line.StartsWith("| ", StringComparison.Ordinal)) == 1
                && hunk.Actual.Any(line => VersionLine().IsMatch(line))),
        // an unhandled exception still crashes; the clr and a nativeaot fail-fast report different negative codes
        new(CRASH_EXIT_CODE, "a crash exits with the native fail-fast code instead of the clr one",
            hunk => hunk.Golden.Count == 1 && hunk.Actual.Count == 1
                && CrashExit().IsMatch(hunk.Golden[0]) && CrashExit().IsMatch(hunk.Actual[0])),
        new(HELP_ANYWHERE, "a --help or -h that used to be rejected as an unknown option or a flag without a value prints that command's help and exits 0",
            hunk => IsRejectedHelpWord(hunk.Golden) && IsHelpOutput(hunk.Actual)),
        new(STRICT_FLAGS, "a config command rejects a flag it does not use as an unknown option; the run that used to succeed (or fail later) now stops at that flag, so what it used to write is not written",
            hunk => IsUnusedFlagOutcome(hunk) || IsUnusedFlagMessage(hunk) || IsTreeChangeOfRejectedRun(hunk)),
        new(UNKNOWN_COMMAND, "an unknown command is reported before any flag problem, echoed as typed, with a suggestion when a command is within two edits",
            hunk => hunk.StartSection == "stderr" && hunk.Golden.Count == 1 && hunk.Actual.Count == 1 && IsUnknownCommandChange(hunk.Golden[0], hunk.Actual[0])),
        new(EMPTY_ENV, "an empty home or state variable counts as unset, so a path that was relative to the working directory is the default location instead",
            hunk => hunk.StartSection == "stdout" && hunk.Golden.Count == hunk.Actual.Count && hunk.Golden.Count > 0
                && hunk.Golden.Zip(hunk.Actual).All(pair => IsRelativeBecameDefault(pair.First, pair.Second))),
        new(UTF8_OUTPUT, "redirected output is UTF-8: characters the old exe wrote in the console code page (or lost) are written intact",
            hunk => hunk.Golden.Count == hunk.Actual.Count && hunk.Golden.Count > 0
                && hunk.Golden.Zip(hunk.Actual).All(pair => IsMangledAsciiSkeleton(pair.First, pair.Second))
                && hunk.Actual.Any(line => line.Any(c => c > '\u007f'))),
        new(TOOLS_VALUE, "--tools followed by an argument that starts with '-' is '--tools requires a value.' instead of an unknown tool named after that argument",
            hunk => hunk.StartSection == "stderr" && hunk.Golden.Count == 1 && hunk.Actual.Count == 1
                && DashToolError().IsMatch(hunk.Golden[0]) && hunk.Actual[0] == "| Error: --tools requires a value."),
        new(SUMMARY_SPACE, "the install summary line loses its trailing space; nothing else on the line changes",
            hunk => hunk.StartSection == "stdout" && hunk.Golden.Count == 1 && hunk.Actual.Count == 1
                && InstallSummary().IsMatch(hunk.Golden[0]) && hunk.Actual[0] == WithoutSummarySpace(hunk.Golden[0])),
    ];

    // the whole step outcome: exit 2, nothing on stdout, and one of the errors a help word used to cause
    static bool IsRejectedHelpWord(IReadOnlyList<string> golden) =>
        golden.Count == 4 && golden[0] == "exit: 2" && golden[1] == "stdout: (empty)" && golden[2].StartsWith("stderr (eol=", StringComparison.Ordinal)
        && RejectedHelpWord().IsMatch(golden[3]);

    // exit 0, a stdout block that is a command's usage text, nothing on stderr
    static bool IsHelpOutput(IReadOnlyList<string> actual) =>
        actual.Count >= 5 && actual[0] == "exit: 0" && actual[1].StartsWith("stdout (eol=", StringComparison.Ordinal) && actual[^1] == "stderr: (empty)"
        && actual.Skip(2).Take(actual.Count - 3).All(line => line.StartsWith("| ", StringComparison.Ordinal) || line == "|")
        && actual.Any(line => line.StartsWith("| Usage: orchestrate ", StringComparison.Ordinal));

    // what each config command reads, by command name. the matcher keeps its own copy so a change to the code's table shows up
    static readonly Dictionary<string, string[]> AcceptedFlags = new(StringComparer.Ordinal)
    {
        ["install"] = ["--tools", "--dry-run", "--backup"],
        ["uninstall"] = ["--tools", "--dry-run"],
        ["init-project"] = ["--tools", "--apply"],
        ["cursor-rules"] = ["--print"],
        ["update"] = ["--dry-run"],
        ["status"] = [],
        ["doctor"] = [],
        ["skill"] = [],
    };

    // the first word of the command line that its command does not read, or null when it reads them all.
    // --tools takes the next word, and a missing or dash-leading value is a different error, so no word is named then
    static string? FirstUnusedFlag(IReadOnlyList<string>? args)
    {
        if (args is null || args.Count == 0 || !AcceptedFlags.TryGetValue(args[0].ToLowerInvariant(), out var accepted))
        {
            return null;
        }

        for (var i = 1; i < args.Count; i++)
        {
            var word = args[i];
            if (word == "--tools" && accepted.Contains("--tools"))
            {
                if (i + 1 >= args.Count || args[i + 1].StartsWith('-'))
                {
                    return null;
                }
                i++;
            }
            else if (!(accepted.Contains(word) || word.StartsWith("--tools=", StringComparison.Ordinal) && accepted.Contains("--tools")))
            {
                // any other word is the same error before and after, so it is not this delta's to forgive
                return IsConfigFlag(word) ? word : null;
            }
        }
        return null;
    }

    static bool IsConfigFlag(string word) => word is "--tools" or "--dry-run" or "--backup" or "--apply" or "--print" || word.StartsWith("--tools=", StringComparison.Ordinal);

    static string? ExpectedUnusedFlagError(DeltaHunk hunk) => FirstUnusedFlag(hunk.Args) is { } flag ? $"| Error: Unknown option '{flag}'." : null;

    // the whole step outcome becomes exit 2 with only the "Unknown option" error for the first flag the command does not read
    static bool IsUnusedFlagOutcome(DeltaHunk hunk) =>
        hunk.Golden.Count >= 4 && hunk.Golden[0].StartsWith("exit: ", StringComparison.Ordinal) && hunk.Golden.Any(line => line.StartsWith("stdout", StringComparison.Ordinal))
        && hunk.Actual.Count == 4 && hunk.Actual[0] == "exit: 2" && hunk.Actual[1] == "stdout: (empty)" && hunk.Actual[2].StartsWith("stderr (eol=", StringComparison.Ordinal)
        && hunk.Actual[3] == ExpectedUnusedFlagError(hunk);

    // only the error line differs: a run that already failed now fails on the unused flag first
    static bool IsUnusedFlagMessage(DeltaHunk hunk) =>
        hunk.StartSection == "stderr" && hunk.Golden.Count == 1 && hunk.Actual.Count == 1
        && hunk.Golden[0].StartsWith("| Error: ", StringComparison.Ordinal) && hunk.Actual[0] == ExpectedUnusedFlagError(hunk);

    // the rejected run no longer changes the files the old run changed. only the scenarios named here ran such a
    // command; a hunk may only drop tree lines the old run produced or leave behind files the old run would have removed
    public static readonly IReadOnlyList<string> RejectedWriteScenarioIds =
    [
        "cli/install-ignores-apply-and-print",
        "init-project/dry-run-flag-is-ignored-by-apply",
        "init-project/backup-flag-is-ignored",
        "uninstall/extra-flags-accepted-and-ignored",
    ];

    static bool IsTreeChangeOfRejectedRun(DeltaHunk hunk)
    {
        if (!RejectedWriteScenarioIds.Contains(hunk.ScenarioId) || FirstUnusedFlag(hunk.Args) is null || !hunk.Golden.All(IsTreeLine))
        {
            return false;
        }

        // every entry on the new side is one the golden has somewhere (a listing line with or without its change marker),
        // and a content line only follows an entry
        var known = (hunk.GoldenText ?? []).Select(TrimMarker).ToHashSet(StringComparer.Ordinal);
        var afterEntry = ContinuesStateFileContent(hunk);
        foreach (var line in hunk.Actual)
        {
            if (line.Length == 0 || line is "tree changes:" or "== final tree" or "  (none)")
            {
                afterEntry = false;
            }
            else if (line.StartsWith("    ", StringComparison.Ordinal))
            {
                if (!afterEntry)
                {
                    return false;
                }
            }
            else if (TreeEntry().IsMatch(TrimMarker(line)) && known.Contains(TrimMarker(line)))
            {
                afterEntry = true;
            }
            else
            {
                return false;
            }
        }
        return true;
    }

    // the state file's entry line hides its content, so after an uninstall that did not run the content differs under an unchanged entry:
    // a hunk that starts inside the content of state/state.json, and has content lines on both sides, is that
    static bool ContinuesStateFileContent(DeltaHunk hunk)
    {
        if (hunk.Golden.Count == 0 || hunk.Actual.Count == 0 || !hunk.Golden[0].StartsWith("    ", StringComparison.Ordinal) || !hunk.Actual[0].StartsWith("    ", StringComparison.Ordinal))
        {
            return false;
        }

        var text = hunk.GoldenText ?? [];
        for (var i = hunk.GoldenLine - 2; i >= 0 && i < text.Count; i--)
        {
            if (!text[i].StartsWith("    ", StringComparison.Ordinal))
            {
                return text[i].StartsWith("state/state.json  F ", StringComparison.Ordinal);
            }
        }
        return false;
    }

    static string TrimMarker(string line) => line.StartsWith("  + ", StringComparison.Ordinal) || line.StartsWith("  ~ ", StringComparison.Ordinal) ? line[4..] : line;

    static bool IsTreeLine(string line) =>
        line.Length == 0 || line is "tree changes:" or "== final tree" or "  (none)"
        || line.StartsWith("  + ", StringComparison.Ordinal) || line.StartsWith("  ~ ", StringComparison.Ordinal) || line.StartsWith("  - ", StringComparison.Ordinal)
        || line.StartsWith("    content", StringComparison.Ordinal) || line.StartsWith("    | ", StringComparison.Ordinal) || line == "    |"
        || TreeEntry().IsMatch(line);

    static readonly string[] SuggestableCommands =
        ["install", "uninstall", "status", "doctor", "init-project", "cursor-rules", "update", "skill", "models", "heartbeat", "help"];

    // routable names, so a message about one of these is not an unknown command. help only routes in lowercase
    static bool IsRoutable(string typed) =>
        typed == "help" || typed.ToLowerInvariant() is "install" or "uninstall" or "status" or "doctor" or "init-project" or "cursor-rules" or "update" or "skill" or "models" or "heartbeat";

    static bool IsUnknownCommandChange(string golden, string actual)
    {
        var message = UnknownCommandMessage().Match(actual);
        if (!message.Success || IsRoutable(message.Groups["typed"].Value))
        {
            return false;
        }

        var typed = message.Groups["typed"].Value;
        var lowered = typed.ToLowerInvariant();
        var best = SuggestableCommands.Select(name => (name, distance: EditDistance(lowered, name))).MinBy(pair => pair.distance);
        var expected = best.distance <= 2 ? $"| Error: Unknown command '{typed}'. Did you mean '{best.name}'? Run orchestrate --help." : $"| Error: Unknown command '{typed}'. Run orchestrate --help.";
        if (actual != expected)
        {
            return false;
        }

        // before: the name lowercased, or the first flag problem the old order reached
        return golden == $"| Error: Unknown command '{lowered}'. Run orchestrate --help." || FlagError().IsMatch(golden);
    }

    static int EditDistance(string a, string b)
    {
        var table = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
        {
            table[i, 0] = i;
        }
        for (var j = 0; j <= b.Length; j++)
        {
            table[0, j] = j;
        }
        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                table[i, j] = Math.Min(table[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1), Math.Min(table[i - 1, j], table[i, j - 1]) + 1);
            }
        }
        return table[a.Length, b.Length];
    }

    // one output line whose path was relative (".codex", "state.json", or nothing) and is now that path under an absolute folder
    static bool IsRelativeBecameDefault(string golden, string actual)
    {
        if (!golden.StartsWith("| ", StringComparison.Ordinal) || !actual.StartsWith("| ", StringComparison.Ordinal))
        {
            return false;
        }

        var common = 0;
        while (common < golden.Length && common < actual.Length && golden[common] == actual[common])
        {
            common++;
        }

        // the first two characters are the "| " marker, so a split never lands inside it
        for (var split = common; split >= 2; split--)
        {
            var before = golden[split..];
            var after = actual[split..];
            if (before.Length == 0 ? IsAbsolute(after) : after.Length > before.Length + 1 && after.EndsWith(before, StringComparison.Ordinal)
                && after[^(before.Length + 1)] is '\\' or '/' && IsAbsolute(after[..^(before.Length + 1)]))
            {
                return true;
            }
        }

        return false;
    }

    // a drive path or a rooted posix path, whatever platform the golden was judged on. the sandbox's own local app data
    // is the one place the harness hides, and it is where the state folder defaults to on windows
    static bool IsAbsolute(string path) =>
        path.Length > 0 && (path.StartsWith("<APPDATA>\\", StringComparison.Ordinal) || path[0] is '/' or '\\' || path.Length > 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '/' or '\\');

    // two output lines that are the same text except where the old exe lost a character: both sides keep their ascii,
    // the new side has real characters where the old one has '?' or U+FFFD or a code page character, or an en or em
    // dash where the old one has a hyphen
    static bool IsMangledAsciiSkeleton(string golden, string actual)
    {
        if (golden == actual || actual.Contains('\uFFFD'))
        {
            return false;
        }

        var before = 0;
        var after = 0;
        while (before < golden.Length || after < actual.Length)
        {
            // the console code page has no dash characters and wrote a hyphen for them
            if (before < golden.Length && after < actual.Length && golden[before] == '-' && actual[after] is '\u2013' or '\u2014')
            {
                before++;
                after++;
                continue;
            }

            var oldIsAscii = before < golden.Length && golden[before] is > '\u0000' and < '\u007f' && golden[before] != '?';
            var newIsAscii = after < actual.Length && actual[after] is > '\u0000' and < '\u007f';
            if (oldIsAscii || newIsAscii)
            {
                // an ascii character must be the same on both sides
                if (!(oldIsAscii && newIsAscii && golden[before] == actual[after]))
                {
                    return false;
                }
                before++;
                after++;
                continue;
            }

            // a run of non-ascii text on the new side stands for a run of lost characters on the old side
            var oldStart = before;
            var newStart = after;
            while (before < golden.Length && !(golden[before] is > '\u0000' and < '\u007f' && golden[before] != '?'))
            {
                before++;
            }
            while (after < actual.Length && !(actual[after] is > '\u0000' and < '\u007f'))
            {
                after++;
            }
            if (before == oldStart || after == newStart)
            {
                return false;
            }
        }

        return true;
    }

    // a stream with mixed line endings shows a stray carriage return as <CR>, after the space
    static string WithoutSummarySpace(string line) => line.EndsWith("<CR>", StringComparison.Ordinal) ? line[..^"<CR>".Length].TrimEnd(' ') + "<CR>" : line.TrimEnd(' ');

    // a "| " content line is stdout only while the last header seen was a stdout one
    static bool IsStdoutOnly(string startSection, IReadOnlyList<string> lines)
    {
        var section = startSection;
        foreach (var line in lines)
        {
            if (line.StartsWith("stdout", StringComparison.Ordinal))
            {
                section = "stdout";
            }
            else if (line.StartsWith("| ", StringComparison.Ordinal) || line == "|")
            {
                if (section != "stdout")
                {
                    return false;
                }
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^\| \d+\.\d+\.\d+\S* \([a-z]+-[a-z0-9]+\)$")]
    private static partial System.Text.RegularExpressions.Regex VersionLine();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\| Install complete: \d+ file change\(s\)( planned)?\. (<CR>)?$")]
    private static partial System.Text.RegularExpressions.Regex InstallSummary();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\| Error: Unknown tool '-[^']*'\. Use codex, claude, cursor, or all\.$")]
    private static partial System.Text.RegularExpressions.Regex DashToolError();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\| Error: (?:Unknown option '(?:--help|-h)'\.|Unknown models option '(?:--help|-h)'\.|--help requires a value\.|Unexpected argument '-h'\.)$")]
    private static partial System.Text.RegularExpressions.Regex RejectedHelpWord();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\S.*  [A-Z] \S")]
    private static partial System.Text.RegularExpressions.Regex TreeEntry();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\| Error: Unknown command '(?<typed>[^']*)'\. (?:Did you mean '[a-z-]+'\? )?Run orchestrate --help\.$")]
    private static partial System.Text.RegularExpressions.Regex UnknownCommandMessage();

    [System.Text.RegularExpressions.GeneratedRegex(@"^\| Error: (?:Unknown option '[^']*'\.|--tools requires a value\.)$")]
    private static partial System.Text.RegularExpressions.Regex FlagError();

    [System.Text.RegularExpressions.GeneratedRegex(@"^exit: -\d+$")]
    private static partial System.Text.RegularExpressions.Regex CrashExit();
}

public static class DeltaLedger
{
    static readonly ConcurrentDictionary<string, int> Counts = new(StringComparer.Ordinal);

    public static void Record(IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            Counts.AddOrUpdate(id, 1, (_, count) => count + 1);
        }
    }

    public static IReadOnlyCollection<string> Fired => Counts.Keys.ToArray();
}
