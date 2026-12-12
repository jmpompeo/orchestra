namespace Orchestrate.Shared.Files;

// the checks that stop an install from writing through a link or over a directory
public static class FileSafety
{
    // true when something exists at path. issue says why it is unsafe to touch
    public static bool TryExistingFile(string path, out string? issue)
    {
        issue = null;
        var entry = GetEntry(path);
        if (entry is null)
        {
            return false;
        }

        if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            issue = "refuses to follow symbolic links or reparse points";
        }
        else if (entry is DirectoryInfo)
        {
            issue = "destination is a directory";
        }
        return true;
    }

    public static bool LinkedParent(string path, string trustedRoot)
    {
        var root = Path.GetFullPath(trustedRoot).TrimEnd(Path.DirectorySeparatorChar);
        for (var current = new DirectoryInfo(Path.GetDirectoryName(path) ?? path); current is not null; current = current.Parent)
        {
            if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return true;
            }

            if (PathRules.Comparer.Equals(Path.GetFullPath(current.FullName).TrimEnd(Path.DirectorySeparatorChar), root))
            {
                break;
            }
        }
        return false;
    }

    public static void Write(string path, byte[] contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, contents);
    }

    // enumerating the parent finds a link even when the name differs only by case
    static FileSystemInfo? GetEntry(string path)
    {
        var parent = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent))
        {
            return null;
        }
        return new DirectoryInfo(parent).EnumerateFileSystemInfos().FirstOrDefault(entry => PathRules.Comparer.Equals(entry.Name, Path.GetFileName(path)));
    }
}
