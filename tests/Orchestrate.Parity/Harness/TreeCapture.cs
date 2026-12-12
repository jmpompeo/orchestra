using System.Text;

namespace Orchestrate.Parity;

public sealed record TreeEntry(string Rel, string Summary, string? Content, string? ContentHeader);

// the post-run file tree under the sandbox root, never following links
public static class TreeCapture
{
    const int SMALL_FILE_BYTES = 200;
    static readonly UTF8Encoding StrictUtf8 = new(false, true);
    static readonly string[] NoisyNames = ["state.json", "heartbeat.js"];
    static readonly string[] CapturedNames = ["CLAUDE.md", "AGENTS.md"];

    public static SortedDictionary<string, TreeEntry> Take(Sandbox sandbox, Normalizer normalizer)
    {
        var entries = new SortedDictionary<string, TreeEntry>(StringComparer.Ordinal);
        Walk(new DirectoryInfo(sandbox.Root), sandbox, normalizer, entries);
        return entries;
    }

    static void Walk(DirectoryInfo directory, Sandbox sandbox, Normalizer normalizer, SortedDictionary<string, TreeEntry> entries)
    {
        var children = directory.EnumerateFileSystemInfos().ToArray();
        if (children.Length == 0 && !string.Equals(directory.FullName.TrimEnd(Path.DirectorySeparatorChar), sandbox.Root, StringComparison.OrdinalIgnoreCase))
        {
            var rel = Relative(directory.FullName, sandbox, normalizer);
            entries[rel] = new TreeEntry(rel, "D (empty directory)", null, null);
        }
        foreach (var child in children)
        {
            var rel = Relative(child.FullName, sandbox, normalizer);
            if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                var target = normalizer.Apply(child.LinkTarget ?? "?");
                entries[rel] = new TreeEntry(rel, $"L -> {target}", null, null);
            }
            else if (child is DirectoryInfo sub)
            {
                Walk(sub, sandbox, normalizer, entries);
            }
            else
            {
                entries[rel] = File((FileInfo)child, rel, normalizer);
            }
        }
    }

    static string Relative(string full, Sandbox sandbox, Normalizer normalizer)
    {
        return normalizer.Apply(Path.GetRelativePath(sandbox.Root, full).Replace('\\', '/'));
    }

    static TreeEntry File(FileInfo file, string rel, Normalizer normalizer)
    {
        var bytes = System.IO.File.ReadAllBytes(file.FullName);
        var hasBom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        string? text = null;
        try
        {
            text = StrictUtf8.GetString(bytes.AsSpan(hasBom ? 3 : 0));
        }
        catch (DecoderFallbackException)
        {
            // binary or invalid utf-8: hash only
        }
        var noisy = NoisyNames.Contains(file.Name, StringComparer.Ordinal);
        var capture = text is not null && (noisy || CapturedNames.Contains(file.Name, StringComparer.Ordinal) || file.Name.Contains(".backup.", StringComparison.Ordinal) || bytes.Length <= SMALL_FILE_BYTES);
        if (!capture)
        {
            return new TreeEntry(rel, $"F size={bytes.Length} sha256={Sandbox.HashBytes(bytes)}", null, null);
        }
        var shown = normalizer.Apply(text!);
        // content that carries normalized noise cannot be hashed raw: its bytes differ run to run
        var summary = noisy || shown != text
            ? $"F normalized-sha256={Sandbox.HashText(shown)}"
            : $"F size={bytes.Length} sha256={Sandbox.HashBytes(bytes)}";
        if (hasBom)
        {
            summary += " bom=yes";
        }
        var collapsed = TextView.CollapseManagedBlock(shown);
        return new TreeEntry(rel, summary, collapsed, null);
    }
}
