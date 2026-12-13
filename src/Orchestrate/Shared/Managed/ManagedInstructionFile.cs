using System.Text;

namespace Orchestrate.Shared.Managed;

// reads and writes a user's CLAUDE.md or AGENTS.md without ever damaging it
public static class ManagedInstructionFile
{
    static readonly UTF8Encoding StrictUtf8 = new(false, true);
    static readonly byte[] Utf8Bom = [0xef, 0xbb, 0xbf];

    // false when the bytes are not valid utf-8, after saying so on out
    public static bool TryRead(string path, TextWriter output, out string text, out bool hasBom)
    {
        var bytes = File.ReadAllBytes(path);
        hasBom = bytes.AsSpan().StartsWith(Utf8Bom);
        try
        {
            text = StrictUtf8.GetString(bytes.AsSpan(hasBom ? Utf8Bom.Length : 0));
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = "";
            output.WriteLine($"CONFLICT {path}: instruction file is not valid UTF-8; convert it to UTF-8 before re-running.");
            return false;
        }
    }

    public static byte[] Encode(string text, bool hasBom) =>
        hasBom ? [.. Utf8Bom, .. StrictUtf8.GetBytes(text)] : StrictUtf8.GetBytes(text);

    // never truncate user instructions: persist a sibling first, then rename it over the destination
    public static void WriteAtomic(string path, byte[] contents, Action<Stream, byte[]>? stageWrite = null)
    {
        var temporary = Path.Combine(Path.GetDirectoryName(path)!, $".orchestra-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
                }

                if (stageWrite is null)
                {
                    stream.Write(contents);
                }
                else
                {
                    stageWrite(stream, contents);
                }
                stream.Flush(flushToDisk: true);
            }
            File.Replace(temporary, path, destinationBackupFileName: null);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
