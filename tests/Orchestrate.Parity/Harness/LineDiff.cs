namespace Orchestrate.Parity;

// StartSection is the golden section ("stdout", "stderr" or "other") the hunk begins in, so a matcher can tell a stdout line from a stderr line that looks the same.
// Args are the words of the nearest "args:" line above the hunk (the command line of the step it belongs to), and GoldenText is every golden line
public sealed record DeltaHunk(string ScenarioId, int GoldenLine, IReadOnlyList<string> Golden, IReadOnlyList<string> Actual, string StartSection = "other", IReadOnlyList<string>? Args = null, IReadOnlyList<string>? GoldenText = null);

// line diff by longest common subsequence, grouped into hunks of adjacent changes
public static class LineDiff
{
    public static IReadOnlyList<DeltaHunk> Hunks(string scenarioId, IReadOnlyList<string> golden, IReadOnlyList<string> actual)
    {
        var prefix = 0;
        while (prefix < golden.Count && prefix < actual.Count && golden[prefix] == actual[prefix])
        {
            prefix++;
        }
        var suffix = 0;
        while (suffix < golden.Count - prefix && suffix < actual.Count - prefix && golden[^(suffix + 1)] == actual[^(suffix + 1)])
        {
            suffix++;
        }
        var a = golden.Skip(prefix).Take(golden.Count - prefix - suffix).ToArray();
        var b = actual.Skip(prefix).Take(actual.Count - prefix - suffix).ToArray();
        var table = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                table[i, j] = a[i] == b[j] ? table[i + 1, j + 1] + 1 : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }
        var hunks = new List<DeltaHunk>();
        List<string> removed = [];
        List<string> added = [];
        var start = 0;
        void Flush()
        {
            if (removed.Count > 0 || added.Count > 0)
            {
                hunks.Add(new DeltaHunk(scenarioId, start + 1, removed, added, SectionAt(golden, start), ArgsAt(golden, start), golden));
                removed = [];
                added = [];
            }
        }
        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && a[x] == b[y])
            {
                Flush();
                x++;
                y++;
                continue;
            }
            if (removed.Count == 0 && added.Count == 0)
            {
                start = prefix + x;
            }
            if (y < b.Length && (x == a.Length || table[x, y + 1] >= table[x + 1, y]))
            {
                added.Add(b[y++]);
            }
            else
            {
                removed.Add(a[x++]);
            }
        }
        Flush();
        return hunks;
    }

    const string ARGS_PREFIX = "args: ";

    static IReadOnlyList<string>? ArgsAt(IReadOnlyList<string> golden, int start)
    {
        for (var i = Math.Min(start, golden.Count - 1); i >= 0; i--)
        {
            if (golden[i].StartsWith(ARGS_PREFIX, StringComparison.Ordinal))
            {
                return golden[i][ARGS_PREFIX.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            }
        }
        return null;
    }

    // the nearest header line above the hunk decides which stream the content lines under it belong to
    static string SectionAt(IReadOnlyList<string> golden, int start)
    {
        for (var i = start - 1; i >= 0; i--)
        {
            if (golden[i].StartsWith("| ", StringComparison.Ordinal) || golden[i] == "|")
            {
                continue;
            }

            return golden[i].StartsWith("stdout", StringComparison.Ordinal) ? "stdout"
                : golden[i].StartsWith("stderr", StringComparison.Ordinal) ? "stderr"
                : "other";
        }

        return "other";
    }
}
