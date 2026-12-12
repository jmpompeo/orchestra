namespace Orchestrate.E2E.Harness;

// a scratch home, state folder and project, so no run touches the real configuration
public sealed class E2eSandbox : IDisposable
{
    E2eSandbox(string root)
    {
        Root = root;
        Directory.CreateDirectory(Home);
        Directory.CreateDirectory(Project);
    }

    public string Root { get; }

    public string Home => Path.Combine(Root, "home");

    public string State => Path.Combine(Root, "state");

    public string Project => Path.Combine(Root, "project");

    public RunOptions Options => new(Project, new Dictionary<string, string>
    {
        ["AGENT_HARNESS_HOME"] = Home,
        ["AGENT_HARNESS_STATE_HOME"] = State,
    });

    public static E2eSandbox Create() => new(Path.Combine(Path.GetTempPath(), "orchestrate-e2e-" + Guid.NewGuid().ToString("N")));

    public Task<CliRun> RunAsync(params string[] args) => OrchestrateProcess.RunAsync(args, Options);

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
