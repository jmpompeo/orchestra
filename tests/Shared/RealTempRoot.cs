// heartbeat refuses any symlinked ancestor of a run dir, and on macOS the temp root (/var/folders/..) sits behind the /var -> /private/var link.
// tests build their scratch dirs from this resolved path instead. compiled into each test project by a link
internal static class RealTempRoot
{
    public static string Path { get; } = Resolve(System.IO.Path.GetTempPath());

    static string Resolve(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        var current = System.IO.Path.GetPathRoot(full)!;
        foreach (var part in full[current.Length..].Split(System.IO.Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = System.IO.Path.Combine(current, part);
            if (new DirectoryInfo(current).ResolveLinkTarget(returnFinalTarget: true) is { } target)
            {
                current = target.FullName;
            }
        }

        return current;
    }
}
