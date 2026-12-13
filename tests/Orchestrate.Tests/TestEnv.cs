using Orchestrate.Cli;

namespace Orchestrate.Tests;

static class TestEnv
{
    public static CliEnvironment Create(bool stdoutRedirected = false, params (string Name, string Value)[] variables) =>
        Create("/work", stdoutRedirected, variables);

    public static CliEnvironment Create(string currentDirectory, bool stdoutRedirected = false, params (string Name, string Value)[] variables)
    {
        var map = variables.ToDictionary(v => v.Name, v => v.Value);
        return new CliEnvironment(
            currentDirectory,
            stdoutRedirected,
            StdinRedirected: false,
            name => map.GetValueOrDefault(name),
            TimeProvider.System,
            "0.0.0",
            TextWriter.Null,
            TextWriter.Null,
            TextReader.Null);
    }
}
