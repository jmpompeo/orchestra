using System.Reflection;

namespace Orchestrate.Cli;

// the only file that touches Console and Environment, built once in Program
public sealed record CliEnvironment(
    string CurrentDirectory,
    bool StdoutRedirected,
    bool StdinRedirected,
    Func<string, string?> GetVariable,
    TimeProvider Clock,
    string Version,
    TextWriter Out,
    TextWriter Error,
    TextReader In,
    string UserProfile = "",
    string LocalAppData = "",
    string? ProcessPath = null)
{
    public static CliEnvironment FromProcess() => new(
        Environment.CurrentDirectory,
        Console.IsOutputRedirected,
        Console.IsInputRedirected,
        Environment.GetEnvironmentVariable,
        TimeProvider.System,
        typeof(CliEnvironment).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
        ConsoleStreams.Output(Console.IsOutputRedirected),
        ConsoleStreams.Error(Console.IsErrorRedirected),
        Console.In,
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.ProcessPath);
}
