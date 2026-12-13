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
        new(TOOLS_VALUE, "--tools followed by an argument that starts with '-' is '--tools requires a value.' instead of an unknown tool named after that argument",
            hunk => hunk.StartSection == "stderr" && hunk.Golden.Count == 1 && hunk.Actual.Count == 1
                && DashToolError().IsMatch(hunk.Golden[0]) && hunk.Actual[0] == "| Error: --tools requires a value."),
        new(SUMMARY_SPACE, "the install summary line loses its trailing space; nothing else on the line changes",
            hunk => hunk.StartSection == "stdout" && hunk.Golden.Count == 1 && hunk.Actual.Count == 1
                && InstallSummary().IsMatch(hunk.Golden[0]) && hunk.Actual[0] == WithoutSummarySpace(hunk.Golden[0])),
    ];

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
