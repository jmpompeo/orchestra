namespace Orchestrate.Shared.Managed;

public enum BlockPresence
{
    Missing,
    Present,
    Malformed,
}

// the <!-- orchestra:begin --> ... <!-- orchestra:end --> block inside a user's own instruction file
public static class ManagedBlock
{
    public const string BEGIN = "<!-- orchestra:begin -->";
    public const string END = "<!-- orchestra:end -->";
    const string SEPARATOR_PREFIX = "<!-- orchestra:separator=";
    const int MAX_SEPARATOR = 2;

    public static BlockPresence Locate(string text, out int start, out int length)
    {
        start = length = 0;
        var begins = MarkerLines(text, BEGIN);
        var ends = MarkerLines(text, END);
        if (begins.Count == 0 && ends.Count == 0)
        {
            return BlockPresence.Missing;
        }

        if (begins.Count != 1 || ends.Count != 1 || ends[0] < begins[0])
        {
            return BlockPresence.Malformed;
        }

        start = begins[0];
        length = ends[0] + END.Length - start;
        return BlockPresence.Present;
    }

    public static string Append(string text, string content)
    {
        var eol = LineEnding(text);
        // a second newline separates an existing final line from the block.
        // record exactly how many newlines we add so removal can restore the prefix
        var separatorCount = text.Length == 0 ? 0 : text.EndsWith('\n') ? 1 : 2;
        return text + string.Concat(Enumerable.Repeat(eol, separatorCount))
            + Wrap(content, eol, separatorCount) + eol;
    }

    public static string Replace(string text, int start, int length, string content)
    {
        var eol = BlockLineEnding(text, start);
        var separatorCount = SeparatorCount(text, start, length, eol);
        return text[..start] + Wrap(content, eol, separatorCount) + text[(start + length)..];
    }

    public static string Remove(string text, int start, int length)
    {
        var eol = BlockLineEnding(text, start);
        var separatorCount = SeparatorCount(text, start, length, eol);
        var before = text[..start];
        if (separatorCount is int count && count > 0)
        {
            var separator = string.Concat(Enumerable.Repeat(eol, count));
            if (before.EndsWith(separator, StringComparison.Ordinal))
            {
                before = before[..^separator.Length];
            }
        }

        var after = text[(start + length)..];
        after = after.StartsWith("\r\n", StringComparison.Ordinal) ? after[2..] : after.StartsWith('\n') ? after[1..] : after;
        return before + after;
    }

    public static bool PreservesEmptyFile(string text, int start, int length) =>
        SeparatorCount(text, start, length, BlockLineEnding(text, start)) == 0;

    // only a line that is exactly the marker counts, so inline mentions in user text are ignored
    static List<int> MarkerLines(string text, string marker)
    {
        var hits = new List<int>();
        for (var position = 0; position <= text.Length;)
        {
            var lineBreak = text.IndexOf('\n', position);
            var lineEnd = lineBreak < 0 ? text.Length : lineBreak;
            if (text.AsSpan(position, lineEnd - position).TrimEnd('\r').SequenceEqual(marker))
            {
                hits.Add(position);
            }

            if (lineBreak < 0)
            {
                break;
            }
            position = lineBreak + 1;
        }
        return hits;
    }

    static string Wrap(string content, string eol, int? separatorCount)
    {
        var metadata = separatorCount is int count ? $"{SEPARATOR_PREFIX}{count} -->{eol}" : "";
        var body = content.Trim().Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", eol, StringComparison.Ordinal);
        return $"{BEGIN}{eol}{metadata}{body}{eol}{END}";
    }

    static string LineEnding(string text)
    {
        var last = text.LastIndexOf('\n');
        return last > 0 && text[last - 1] == '\r' ? "\r\n" : "\n";
    }

    static string BlockLineEnding(string text, int start) =>
        text.AsSpan(start + BEGIN.Length).StartsWith("\r\n") ? "\r\n" : "\n";

    // legacy blocks do not identify which preceding whitespace is theirs, so they report null
    static int? SeparatorCount(string text, int start, int length, string eol)
    {
        var firstLine = start + BEGIN.Length + eol.Length;
        var end = start + length;
        for (var count = 0; count <= MAX_SEPARATOR; count++)
        {
            var marker = $"{SEPARATOR_PREFIX}{count} -->{eol}";
            if (firstLine + marker.Length <= end && text.AsSpan(firstLine, marker.Length).SequenceEqual(marker))
            {
                return count;
            }
        }
        return null;
    }
}
