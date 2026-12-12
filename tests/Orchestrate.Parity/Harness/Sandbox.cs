using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Orchestrate.Parity;

// one fresh temp root per scenario: fake home, state dir, project cwd and a tmp dir
public sealed class Sandbox : IDisposable
{
    public const string HOME = "home";
    public const string STATE = "state";
    public const string PROJECT = "project";
    public const string TMP = "tmp";
    public const string XDG = "xdg";

    static readonly UTF8Encoding Utf8NoBom = new(false);
    int? port;
    readonly List<IDisposable> held = [];

    Sandbox(string root)
    {
        Root = root;
    }

    public string Root { get; }
    public string HomeDir => Abs(HOME);
    public string StateDir => Abs(STATE);
    public string ProjectDir => Abs(PROJECT);
    public string TmpDir => Abs(TMP);
    public string XdgDir => Abs(XDG);
    public string StateFile => Abs(STATE + "/state.json");

    public int Port => port ??= FreePort();

    public static Sandbox Create()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "orchestra-parity-" + Guid.NewGuid().ToString("N")));
        var sandbox = new Sandbox(root);
        Directory.CreateDirectory(sandbox.HomeDir);
        Directory.CreateDirectory(sandbox.ProjectDir);
        Directory.CreateDirectory(sandbox.TmpDir);
        Directory.CreateDirectory(sandbox.XdgDir);
        // the state dir is created by the program under test, like a first run
        return sandbox;
    }

    public string Abs(string rel)
    {
        return Path.GetFullPath(Path.Combine(Root, rel.Replace('/', Path.DirectorySeparatorChar)));
    }

    public string Expand(string text)
    {
        return text
            .Replace("{home}", HomeDir, StringComparison.Ordinal)
            .Replace("{state}", StateDir, StringComparison.Ordinal)
            .Replace("{project}", ProjectDir, StringComparison.Ordinal)
            .Replace("{tmp}", TmpDir, StringComparison.Ordinal)
            .Replace("{root}", Root, StringComparison.Ordinal)
            .Replace("{port}", text.Contains("{port}", StringComparison.Ordinal) ? Port.ToString(System.Globalization.CultureInfo.InvariantCulture) : "", StringComparison.Ordinal);
    }

    public void Write(string rel, string content)
    {
        WriteBytes(rel, Utf8NoBom.GetBytes(content));
    }

    public void WriteBom(string rel, string content)
    {
        WriteBytes(rel, [.. Encoding.UTF8.GetPreamble(), .. Utf8NoBom.GetBytes(content)]);
    }

    public void WriteBytes(string rel, byte[] content)
    {
        var path = Abs(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    public void Append(string rel, string content)
    {
        File.AppendAllText(Abs(rel), content, Utf8NoBom);
    }

    public string Read(string rel)
    {
        return File.ReadAllText(Abs(rel));
    }

    public byte[] ReadBytes(string rel)
    {
        return File.ReadAllBytes(Abs(rel));
    }

    public bool Exists(string rel)
    {
        return File.Exists(Abs(rel)) || Directory.Exists(Abs(rel));
    }

    public void Mkdir(string rel)
    {
        Directory.CreateDirectory(Abs(rel));
    }

    public void Delete(string rel)
    {
        var path = Abs(rel);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public string Sha(string rel)
    {
        return HashBytes(File.ReadAllBytes(Abs(rel)));
    }

    public static string HashBytes(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    public static string HashText(string text)
    {
        return HashBytes(Utf8NoBom.GetBytes(text));
    }

    // a directory junction needs no privilege on windows; symlinks do
    public void Junction(string linkRel, string targetRel)
    {
        var link = Abs(linkRel);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        Directory.CreateDirectory(Abs(targetRel));
        if (OperatingSystem.IsWindows())
        {
            var info = new ProcessStartInfo("cmd.exe") { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            info.ArgumentList.Add("/c");
            info.ArgumentList.Add("mklink");
            info.ArgumentList.Add("/J");
            info.ArgumentList.Add(link);
            info.ArgumentList.Add(Abs(targetRel));
            using var process = Process.Start(info)!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new ScenarioSkipped("could not create a directory junction");
            }
        }
        else
        {
            Directory.CreateSymbolicLink(link, Abs(targetRel));
        }
    }

    public void FileSymlink(string linkRel, string targetRel)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Abs(linkRel))!);
            File.CreateSymbolicLink(Abs(linkRel), Abs(targetRel));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            throw new ScenarioSkipped("file symlinks need elevation or developer mode here: " + ex.Message);
        }
    }

    // state.json helpers: records use real absolute paths, like the program writes them
    public void WriteState(params (string Rel, string Hash)[] records)
    {
        var files = new JsonObject();
        foreach (var (rel, hash) in records)
        {
            files[Abs(rel)] = hash;
        }
        var doc = new JsonObject { ["Version"] = 1, ["Files"] = files };
        Write(STATE + "/state.json", doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    public void TrackInState(string rel, string hash)
    {
        var doc = File.Exists(StateFile) ? JsonNode.Parse(File.ReadAllText(StateFile))!.AsObject() : new JsonObject { ["Version"] = 1, ["Files"] = new JsonObject() };
        doc["Files"]![Abs(rel)] = hash;
        Write(STATE + "/state.json", doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    public void UntrackInState(string rel)
    {
        var doc = JsonNode.Parse(File.ReadAllText(StateFile))!.AsObject();
        doc["Files"]!.AsObject().Remove(Abs(rel));
        Write(STATE + "/state.json", doc.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }

    public IReadOnlyDictionary<string, string> Env()
    {
        return new Dictionary<string, string>
        {
            ["AGENT_HARNESS_HOME"] = HomeDir,
            ["AGENT_HARNESS_STATE_HOME"] = StateDir,
            ["XDG_STATE_HOME"] = XdgDir,
            ["USERPROFILE"] = HomeDir,
            ["HOME"] = HomeDir,
            ["LOCALAPPDATA"] = Abs("appdata/local"),
            ["APPDATA"] = Abs("appdata/roaming"),
            ["TEMP"] = TmpDir,
            ["TMP"] = TmpDir,
            ["TMPDIR"] = TmpDir
        };
    }

    // occupy the loopback port so a collector cannot bind it
    public void HoldHttpPrefix()
    {
        var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        listener.Start();
        held.Add(listener);
    }

    public void Dispose()
    {
        foreach (var item in held)
        {
            item.Dispose();
        }
        if (Environment.GetEnvironmentVariable("ORCHESTRA_PARITY_KEEP") == "1" || !Directory.Exists(Root))
        {
            return;
        }
        try
        {
            UnlinkReparsePoints(new DirectoryInfo(Root));
            Directory.Delete(Root, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // temp cleanup is best effort
        }
    }

    static void UnlinkReparsePoints(DirectoryInfo directory)
    {
        // unlink junctions and symlinks first so a recursive delete cannot follow them
        foreach (var child in directory.EnumerateDirectories().ToArray())
        {
            if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                child.Delete(false);
            }
            else
            {
                UnlinkReparsePoints(child);
            }
        }
    }

    static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var chosen = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return chosen;
    }
}

public sealed class ScenarioSkipped(string reason) : Exception(reason);
