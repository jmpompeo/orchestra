using System.Diagnostics;
using System.Text;

namespace Orchestrate.Parity;

public sealed record RunOutcome(int? ExitCode, string Stdout, string Stderr, IReadOnlyList<string> Probes);

public sealed record HttpProbe(string Label, string Method, string Path, string? ContentType, string? Body = null, byte[]? BodyBytes = null, string? ContentEncoding = null);

// drives the executable under test as a child process. the only coupling to an implementation is its path.
public static class ChildRunner
{
    public const string EXE_ENV = "ORCHESTRA_PARITY_EXE";
    static readonly TimeSpan ProcessTimeout = TimeSpan.FromSeconds(60);
    static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(20);
    static readonly string[] AmbientVariables = ["CLAUDECODE", "CODEX_SANDBOX", "CODEX_SANDBOX_NETWORK_DISABLED", "AGENT_HARNESS_HOME", "AGENT_HARNESS_STATE_HOME", "XDG_STATE_HOME"];

    public static string ExePath()
    {
        var path = Environment.GetEnvironmentVariable(EXE_ENV);
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || !File.Exists(path))
        {
            throw new ParityConfigException(
                $"{EXE_ENV} must be the absolute path of the executable to judge (got '{path ?? "<unset>"}'). " +
                "Build the legacy oracle with: dotnet build src/AgentHarness/AgentHarness.csproj -c Release, then set " +
                $"{EXE_ENV}=<repo>/src/AgentHarness/bin/Release/net10.0/orchestrate.exe");
        }
        return path;
    }

    public static async Task<RunOutcome> RunAsync(Sandbox sandbox, string[] args, string? stdin, IReadOnlyDictionary<string, string>? env = null)
    {
        using var process = Start(sandbox, args, env);
        var stdout = ReadAllAsync(process.StandardOutput);
        var stderr = ReadAllAsync(process.StandardError);
        try
        {
            if (stdin is not null)
            {
                await process.StandardInput.BaseStream.WriteAsync(new UTF8Encoding(false).GetBytes(stdin));
                await process.StandardInput.BaseStream.FlushAsync();
            }
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // the child exited before reading its stdin
        }
        using var timeout = new CancellationTokenSource(ProcessTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(true);
            throw new TimeoutException($"{string.Join(' ', args)} did not exit within {ProcessTimeout}.");
        }
        return new RunOutcome(process.ExitCode, await stdout, await stderr, []);
    }

    // collect-claude never exits by itself: wait for ready, probe it over loopback, then kill it
    public static async Task<RunOutcome> RunCollectorAsync(Sandbox sandbox, string[] args, IReadOnlyList<HttpProbe> probes)
    {
        using var process = Start(sandbox, args);
        process.StandardInput.Close();
        var stderr = ReadAllAsync(process.StandardError);
        var stdout = new StringBuilder();
        var results = new List<string>();
        var exited = false;
        using (var ready = new CancellationTokenSource(ReadyTimeout))
        {
            try
            {
                while (true)
                {
                    var line = await process.StandardOutput.ReadLineAsync(ready.Token);
                    if (line is null)
                    {
                        exited = true;
                        break;
                    }
                    stdout.Append(line).Append('\n');
                    if (line.StartsWith("Claude usage collector ready", StringComparison.Ordinal))
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                process.Kill(true);
                throw new TimeoutException("collect-claude never reported ready.");
            }
        }
        if (exited)
        {
            await process.WaitForExitAsync();
            return new RunOutcome(process.ExitCode, stdout.ToString(), await stderr, results);
        }
        using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(15) };
        foreach (var probe in probes)
        {
            results.Add(await SendAsync(client, sandbox, probe));
        }
        process.Kill(true);
        await process.WaitForExitAsync();
        stdout.Append(await process.StandardOutput.ReadToEndAsync());
        return new RunOutcome(null, stdout.ToString(), await stderr, results);
    }

    static async Task<string> SendAsync(HttpClient client, Sandbox sandbox, HttpProbe probe)
    {
        using var request = new HttpRequestMessage(new HttpMethod(probe.Method), $"http://127.0.0.1:{sandbox.Port}{probe.Path}");
        if (probe.Body is not null || probe.BodyBytes is not null)
        {
            request.Content = new ByteArrayContent(probe.BodyBytes ?? new UTF8Encoding(false).GetBytes(probe.Body!));
            if (probe.ContentType is not null)
            {
                request.Content.Headers.TryAddWithoutValidation("Content-Type", probe.ContentType);
            }
            if (probe.ContentEncoding is not null)
            {
                request.Content.Headers.TryAddWithoutValidation("Content-Encoding", probe.ContentEncoding);
            }
        }
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        return $"{probe.Label}: {probe.Method} {probe.Path} -> {(int)response.StatusCode} body={(body.Length == 0 ? "(empty)" : body)}";
    }

    static Process Start(Sandbox sandbox, string[] args, IReadOnlyDictionary<string, string>? env = null)
    {
        var info = new ProcessStartInfo(ExePath())
        {
            WorkingDirectory = sandbox.ProjectDir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args)
        {
            info.ArgumentList.Add(sandbox.Expand(arg));
        }
        foreach (var name in AmbientVariables)
        {
            info.Environment.Remove(name);
        }
        foreach (var (name, value) in sandbox.Env())
        {
            info.Environment[name] = value;
        }
        foreach (var (name, value) in env ?? new Dictionary<string, string>())
        {
            info.Environment[name] = sandbox.Expand(value);
        }
        return Process.Start(info) ?? throw new InvalidOperationException("Could not start " + info.FileName);
    }

    static Task<string> ReadAllAsync(StreamReader reader)
    {
        return Task.Run(reader.ReadToEndAsync);
    }
}

public sealed class ParityConfigException(string message) : Exception(message);
