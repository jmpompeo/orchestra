using System.Text;

namespace Orchestrate.Parity;

// turns raw text into stable golden lines: eol style is a header, odd line endings stay visible
public static class TextView
{
    const string BEGIN_MARKER = "<!-- orchestra:begin -->";
    const string END_MARKER = "<!-- orchestra:end -->";
    const string SEPARATOR_PREFIX = "<!-- orchestra:separator=";

    public static IReadOnlyList<string> Lines(string text, out string header)
    {
        text = text.Replace("\uFEFF", "<BOM>", StringComparison.Ordinal);
        var crlf = CountOf(text, "\r\n");
        var lf = CountOf(text, "\n") - crlf;
        var strayCr = CountOf(text, "\r") - crlf;
        var eol = (crlf, lf, strayCr) switch
        {
            (0, 0, 0) => "none",
            (_, 0, 0) => "CRLF",
            (0, _, 0) => "LF",
            _ => "mixed"
        };
        header = $"eol={eol} final-newline={(text.EndsWith('\n') ? "yes" : "no")}";
        var shown = eol == "mixed" ? text.Replace("\r", "<CR>", StringComparison.Ordinal) : text.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (shown.EndsWith('\n'))
        {
            shown = shown[..^1];
        }
        return shown.Split('\n');
    }

    public static void Block(StringBuilder output, string indent, string label, string text)
    {
        if (text.Length == 0)
        {
            output.Append(indent).Append(label).AppendLine(": (empty)");
            return;
        }
        var lines = Lines(text, out var header);
        output.Append(indent).Append(label).Append(" (").Append(header).AppendLine("):");
        foreach (var line in lines)
        {
            output.Append(indent).Append("| ").AppendLine(line);
        }
    }

    // the managed block body is large and fixed, so show it as a line count and hash
    public static string CollapseManagedBlock(string text)
    {
        var lines = text.Split('\n');
        var begins = new List<int>();
        var ends = new List<int>();
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].TrimEnd('\r');
            if (trimmed == BEGIN_MARKER)
            {
                begins.Add(i);
            }
            else if (trimmed == END_MARKER)
            {
                ends.Add(i);
            }
        }
        if (begins.Count != 1 || ends.Count != 1 || ends[0] <= begins[0])
        {
            return text;
        }
        var first = begins[0] + 1;
        if (first < ends[0] && lines[first].StartsWith(SEPARATOR_PREFIX, StringComparison.Ordinal))
        {
            first++;
        }
        var body = string.Join('\n', lines[first..ends[0]]);
        var summary = $"<managed block body: {ends[0] - first} lines, sha256={Sandbox.HashText(body)}>";
        return string.Join('\n', [.. lines[..first], summary, .. lines[ends[0]..]]);
    }

    static int CountOf(string text, string needle)
    {
        var count = 0;
        for (var index = text.IndexOf(needle, StringComparison.Ordinal); index >= 0; index = text.IndexOf(needle, index + needle.Length, StringComparison.Ordinal))
        {
            count++;
        }
        return count;
    }
}
