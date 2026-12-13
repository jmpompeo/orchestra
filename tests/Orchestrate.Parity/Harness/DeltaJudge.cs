using System.Text;

namespace Orchestrate.Parity;

// an approved, narrow difference between legacy and rewrite. matchers see one hunk and accept it or not.
public sealed record Delta(string Id, string Description, Func<DeltaHunk, bool> Matcher);

public sealed record Verdict(bool Passed, IReadOnlyList<string> Fired, string Message);

public sealed class DeltaJudge(IReadOnlyList<Delta> registry)
{
    const int MAX_SHOWN_LINES = 60;

    public Verdict Judge(string scenarioId, IReadOnlyList<string> declared, string golden, string actual)
    {
        if (golden == actual)
        {
            return new Verdict(true, [], "");
        }
        var unknown = declared.Where(id => registry.All(delta => delta.Id != id)).ToArray();
        var goldenLines = Split(golden);
        var hunks = LineDiff.Hunks(scenarioId, goldenLines, Split(actual));
        var allowed = registry.Where(delta => declared.Contains(delta.Id, StringComparer.Ordinal)).ToArray();
        var fired = new List<string>();
        var rejected = new List<DeltaHunk>();
        foreach (var hunk in hunks)
        {
            var accepted = allowed.FirstOrDefault(delta => delta.Matcher(hunk));
            if (accepted is null)
            {
                rejected.Add(hunk);
            }
            else
            {
                fired.Add(accepted.Id);
            }
        }
        if (unknown.Length > 0)
        {
            return new Verdict(false, [], $"scenario {scenarioId} declares unknown delta(s): {string.Join(", ", unknown)}\n" + Describe(scenarioId, declared, goldenLines, hunks));
        }
        return rejected.Count == 0
            ? new Verdict(true, fired, "")
            : new Verdict(false, [], Describe(scenarioId, declared, goldenLines, rejected));
    }

    static string[] Split(string text)
    {
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }

    static string Describe(string scenarioId, IReadOnlyList<string> declared, string[] golden, IReadOnlyList<DeltaHunk> hunks)
    {
        var text = new StringBuilder();
        text.AppendLine($"scenario {scenarioId}: output differs from its golden in {hunks.Count} place(s); declared deltas: {(declared.Count == 0 ? "(none)" : string.Join(", ", declared))}");
        var shown = 0;
        foreach (var hunk in hunks)
        {
            if (shown >= MAX_SHOWN_LINES)
            {
                text.AppendLine("... more differences not shown (rerun a single scenario or set ORCHESTRA_PARITY_RECORD=1 to inspect the new golden)");
                break;
            }
            text.AppendLine($"@@ golden line {hunk.GoldenLine} @@");
            var contextStart = Math.Max(0, hunk.GoldenLine - 3);
            for (var i = contextStart; i < hunk.GoldenLine - 1 && i < golden.Length; i++)
            {
                text.AppendLine("  " + golden[i]);
            }
            foreach (var line in hunk.Golden)
            {
                text.AppendLine("- " + line);
                shown++;
            }
            foreach (var line in hunk.Actual)
            {
                text.AppendLine("+ " + line);
                shown++;
            }
        }
        return text.ToString();
    }
}
