namespace Orchestrate.Features.Heartbeat;

// resolves the run directory and refuses anything reachable through a link
static class HeartbeatPaths
{
    public const string STATE_FILE = "heartbeat.js";
    public const string DASHBOARD_FILE = "dashboard.html";
    public const string LOCK_FILE = ".heartbeat.lock";

    public static string FileFor(string directory, bool createDirectory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new ArgumentException("--dir must name a directory.");
        }

        var full = Path.GetFullPath(directory);
        var ancestor = full;
        while (!Directory.Exists(ancestor))
        {
            if (File.Exists(ancestor))
            {
                throw new InvalidOperationException($"A file blocks heartbeat directory {ancestor}.");
            }

            var parent = Path.GetDirectoryName(ancestor);
            if (parent is null || parent == ancestor)
            {
                throw new InvalidOperationException("Heartbeat directory has no existing ancestor.");
            }

            ancestor = parent;
        }
        for (var current = full; current != ancestor; current = Path.GetDirectoryName(current)!)
        {
            RefuseLink(current);
        }

        for (var current = ancestor; current is not null; current = Path.GetDirectoryName(current))
        {
            RefuseLink(current);
            if (Path.GetPathRoot(current) == current)
            {
                break;
            }
        }
        if (createDirectory)
        {
            Directory.CreateDirectory(full);
        }
        else if (!Directory.Exists(full))
        {
            throw new InvalidOperationException("Heartbeat directory does not exist.");
        }

        return Path.Combine(full, STATE_FILE);
    }

    public static string DashboardFor(string stateFile) => Path.Combine(Path.GetDirectoryName(stateFile)!, DASHBOARD_FILE);

    static void RefuseLink(string path)
    {
        var info = new DirectoryInfo(path);
        if (info.LinkTarget is not null || (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0))
        {
            throw new InvalidOperationException($"Linked heartbeat path is not allowed: {path}");
        }
    }

    public static void RefuseLinkedFile(string path)
    {
        var info = new FileInfo(path);
        if (info.LinkTarget is not null || (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0))
        {
            throw new InvalidOperationException($"Linked heartbeat file is not allowed: {path}");
        }
    }
}
