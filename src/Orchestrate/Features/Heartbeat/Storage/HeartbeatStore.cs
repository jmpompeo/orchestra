using System.Diagnostics;
using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

// reads and atomically replaces heartbeat.js, one writer at a time through a lock file
static class HeartbeatStore
{
    const string PREFIX = "window.ORCHESTRA_HEARTBEAT = ";
    static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(5);
    const int LOCK_RETRY_MS = 25;

    public static FileStream Lock(string file)
    {
        var path = Path.Combine(Path.GetDirectoryName(file)!, HeartbeatPaths.LOCK_FILE);
        HeartbeatPaths.RefuseLinkedFile(path);
        var timer = Stopwatch.StartNew();
        while (true)
        {
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (timer.Elapsed < LockTimeout) { Thread.Sleep(LOCK_RETRY_MS); }
        }
    }

    public static HeartbeatState Read(string file)
    {
        HeartbeatPaths.RefuseLinkedFile(file);
        var script = File.ReadAllText(file);
        if (!script.StartsWith(PREFIX, StringComparison.Ordinal) || !script.EndsWith(';'))
        {
            throw new InvalidOperationException("Heartbeat file has an invalid format.");
        }

        HeartbeatState? state;
        try { state = JsonSerializer.Deserialize(script[PREFIX.Length..^1], HeartbeatJson.Default.HeartbeatState); }
        catch (JsonException) { throw new InvalidOperationException("Heartbeat file contains invalid JSON."); }
        if (state is null || !Validation.ValidState(state))
        {
            throw new InvalidOperationException("Heartbeat file has invalid run metadata.");
        }

        return state;
    }

    public static void Write(string file, HeartbeatState state, bool overwrite)
    {
        HeartbeatPaths.RefuseLinkedFile(file);
        var temporary = Path.Combine(Path.GetDirectoryName(file)!, $".heartbeat.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(PREFIX + JsonSerializer.Serialize(state, HeartbeatJson.Default.HeartbeatState) + ";");
            }

            HeartbeatPaths.RefuseLinkedFile(file);
            File.Move(temporary, file, overwrite);
        }
        finally { if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
