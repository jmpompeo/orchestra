using System.Diagnostics;
using System.Text;

namespace Orchestrate.E2E.Harness;

public sealed record CliRun(int ExitCode, string Stdout, byte[] StdoutBytes, string Stderr, byte[] StderrBytes)
{
    public string[] Lines => Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

// where and how to run the exe. env is added on top of the inherited environment
public sealed record RunOptions(string? WorkingDirectory = null, IReadOnlyDictionary<string, string>? Env = null, bool Agent = false);

public static class OrchestrateProcess
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    static readonly string[] AgentEnvVars = ["CLAUDECODE", "CODEX_SANDBOX", "CODEX_SANDBOX_NETWORK_DISABLED"];

    public static ProcessStartInfo StartInfo(string[] args, RunOptions? options = null)
    {
        var psi = new ProcessStartInfo(NativeExe.Path, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            // a child with no window gets its own console on windows, with the OEM code page, like a script run by a service
            CreateNoWindow = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (options?.WorkingDirectory is { } directory)
        {
            psi.WorkingDirectory = directory;
        }

        // the suite may itself run under an agent, which would change the output mode
        foreach (var name in AgentEnvVars)
        {
            psi.Environment.Remove(name);
        }

        if (options?.Agent == true)
        {
            psi.Environment["CLAUDECODE"] = "1";
        }

        foreach (var (name, value) in options?.Env ?? new Dictionary<string, string>())
        {
            psi.Environment[name] = value;
        }
        return psi;
    }

    public static Task<CliRun> RunAsync(params string[] args) => RunAsync(args, new RunOptions());

    public static Task<CliRun> RunAsync(string[] args, bool agent) => RunAsync(args, new RunOptions(Agent: agent));

    public static async Task<CliRun> RunAsync(string[] args, RunOptions options)
    {
        using var process = Process.Start(StartInfo(args, options))!;
        // nothing is typed at a script, so stdin is closed straight away and counts as redirected
        process.StandardInput.Close();
        using var stdout = new MemoryStream();
        var copy = process.StandardOutput.BaseStream.CopyToAsync(stdout);
        using var stderr = new MemoryStream();
        var copyErr = process.StandardError.BaseStream.CopyToAsync(stderr);
        using var cts = new CancellationTokenSource(Timeout);
        await process.WaitForExitAsync(cts.Token);
        await copy;
        await copyErr;
        var bytes = stdout.ToArray();
        var errBytes = stderr.ToArray();
        return new CliRun(process.ExitCode, Encoding.UTF8.GetString(bytes), bytes, Encoding.UTF8.GetString(errBytes), errBytes);
    }
}
