using System.Security.Cryptography;

namespace Orchestrate.Features.Heartbeat;

// dashboard.html is owned by the run only while its SHA-256 matches the one stored in the state
static class DashboardFile
{
    const string TEMPLATE_SUFFIX = "skills/prep/templates/dashboard.html";

    // the template ships inside the exe. the csproj embeds it under any prefix that ends with the repo path
    public static byte[] EmbeddedTemplate()
    {
        var assembly = typeof(DashboardFile).Assembly;
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.Replace('\\', '/').EndsWith(TEMPLATE_SUFFIX, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Embedded asset not found: {TEMPLATE_SUFFIX}");
        using var stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded asset not found: {TEMPLATE_SUFFIX}");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));

    public static void Check(string stateFile, HeartbeatState state)
    {
        var path = HeartbeatPaths.DashboardFor(stateFile);
        HeartbeatPaths.RefuseLinkedFile(path);
        if (Directory.Exists(path))
        {
            throw new InvalidOperationException("A directory blocks dashboard.html.");
        }

        if (File.Exists(path) && (state.DashboardHash is null || Hash(path) != state.DashboardHash))
        {
            throw new InvalidOperationException("Preserving modified or unowned dashboard.html; move it aside explicitly before generating the canonical dashboard.");
        }
    }

    public static void Write(string stateFile, HeartbeatState state, Func<byte[]> template, bool overwrite = true)
    {
        var path = HeartbeatPaths.DashboardFor(stateFile);
        var temporary = Path.Combine(Path.GetDirectoryName(stateFile)!, $".dashboard.{Guid.NewGuid():N}.tmp");
        try
        {
            var bytes = template();
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(bytes);
            }

            Check(stateFile, state);
            File.Move(temporary, path, overwrite: overwrite);
            state.DashboardHash = Hash(path);
        }
        finally { if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    // roll back only the unchanged dashboard created by this initialization
    public static void RemoveIfOwned(string stateFile, HeartbeatState state)
    {
        var dashboard = HeartbeatPaths.DashboardFor(stateFile);
        HeartbeatPaths.RefuseLinkedFile(dashboard);
        if (File.Exists(dashboard) && Hash(dashboard) == state.DashboardHash)
        {
            File.Delete(dashboard);
        }
    }
}
