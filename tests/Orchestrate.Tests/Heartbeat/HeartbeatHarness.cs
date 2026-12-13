using Orchestrate.Features.Heartbeat;
using Orchestrate.Cli;

namespace Orchestrate.Tests.Heartbeat;

sealed record HeartbeatRun(int ExitCode, string Stdout, string Stderr);

// time only moves when a test moves it
sealed class FakeClock(DateTimeOffset start) : TimeProvider
{
    DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

static class Repo
{
    public static string Root { get; } = FindRoot();

    public static byte[] DashboardTemplate() => File.ReadAllBytes(Path.Combine(Root, "skills", "prep", "templates", "dashboard.html"));

    public static string Fixture(string name) => File.ReadAllText(Path.Combine(Root, "tests", "Orchestrate.Tests", "Heartbeat", "Fixtures", name));

    static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Orchestrate.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("repo root not found");
    }
}

// runs heartbeat calls in this process. nothing touches Console
sealed class HeartbeatHarness : IDisposable
{
    readonly TempDir _temp = TempDir.Create();

    public FakeClock Clock { get; } = new(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));

    public string Root => _temp.Path;

    public string RunDir => Path.Combine(Root, "run");

    public string StateFile => Path.Combine(RunDir, "heartbeat.js");

    public CliEnvironment CreateEnv(StringWriter output, StringWriter error, string stdin) => new(
        Root, StdoutRedirected: true, StdinRedirected: true, _ => null, Clock, "0.0.0", output, error, new StringReader(stdin));

    // runs through the real app, so routing, help and the error boundary are the ones users get
    public async Task<int> ExecuteAsync(string[] args, StringWriter output, StringWriter error, string stdin, CancellationToken ct = default) =>
        (int)await new OrchestrateApp(CreateEnv(output, error, stdin), ct).RunAsync(["heartbeat", .. args]);

    public async Task<HeartbeatRun> RunAsync(string[] args, string stdin = "", CancellationToken ct = default)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await ExecuteAsync(args, output, error, stdin, ct);
        return new HeartbeatRun(exit, output.ToString(), error.ToString());
    }

    public Task<HeartbeatRun> WithStdin(string stdin, params string[] args) => RunAsync(args, stdin);

    public Task<HeartbeatRun> Hb(params string[] args) => RunAsync(args);

    public Task<HeartbeatRun> InitAsync(string? dir = null, string runId = "test-run", params string[] extra) =>
        Hb(["init", "--dir", dir ?? RunDir, "--run-id", runId, "--total-tasks", "3", "--time-budget-minutes", "10", "--stale-after-seconds", "30", .. extra]);

    public async Task<System.Text.Json.JsonElement> StatusAsync(string? dir = null)
    {
        var run = await Hb("status", "--dir", dir ?? RunDir);
        return System.Text.Json.JsonDocument.Parse(run.Stdout).RootElement.Clone();
    }

    public void Dispose() => _temp.Dispose();
}
