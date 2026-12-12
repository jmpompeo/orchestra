using Orchestrate.Cli;
using Orchestrate.Shared;

namespace Orchestrate.Tests;

// an isolated home, state folder and project directory, with an environment pointed at them
sealed class Sandbox : IDisposable
{
    Sandbox(string root)
    {
        Root = root;
        Home = Path.Combine(root, "home");
        State = Path.Combine(root, "state");
        Project = Path.Combine(root, "project");
        Directory.CreateDirectory(Project);
    }

    public string Root { get; }

    public string Home { get; }

    public string State { get; }

    public string Project { get; }

    public string StatePath => Path.Combine(State, "state.json");

    public static Sandbox Create() => new(Path.Combine(Path.GetTempPath(), "orchestra-tests-" + Guid.NewGuid().ToString("N")));

    public string HomeFile(params string[] parts) => Path.Combine([Home, .. parts]);

    public string ProjectFile(params string[] parts) => Path.Combine([Project, .. parts]);

    // stdin is redirected by default, like every script and CI run. pass text to model a terminal answering the prompt
    public CliEnvironment Env(string? terminalInput = null, string? currentDirectory = null, Dictionary<string, string>? extra = null)
    {
        var variables = new Dictionary<string, string>
        {
            ["AGENT_HARNESS_HOME"] = Home,
            ["AGENT_HARNESS_STATE_HOME"] = State,
        };
        foreach (var (name, value) in extra ?? [])
        {
            variables[name] = value;
        }

        return new CliEnvironment(
            currentDirectory ?? Project,
            StdoutRedirected: true,
            StdinRedirected: terminalInput is null,
            name => variables.GetValueOrDefault(name),
            TimeProvider.System,
            "0.0.0",
            TextWriter.Null,
            TextWriter.Null,
            new StringReader(terminalInput ?? ""),
            UserProfile: Path.Combine(Root, "profile"),
            LocalAppData: Path.Combine(Root, "localappdata"));
    }

    public Task<Captured> RunAsync(params string[] args) => InProcess.RunAsync(Env(), args);

    public Task<Captured> RunInProjectAsync(params string[] args) => InProcess.RunAsync(Env(currentDirectory: Project), args);

    public RunContext Context(string? terminalInput = null) => new(Env(terminalInput));

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
