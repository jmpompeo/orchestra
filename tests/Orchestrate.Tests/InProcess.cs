using Orchestrate.Cli;

namespace Orchestrate.Tests;

public sealed record Captured(int ExitCode, string Stdout, string Stderr);

// runs code in this process and captures what it prints, so output tests need no native exe
static class InProcess
{
    public const string CONSOLE = "console";

    // the app writes through env.Out and env.Error, so nothing global is swapped and tests can run in parallel
    public static async Task<Captured> RunAsync(CliEnvironment env, params string[] args)
    {
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var exit = await new OrchestrateApp(env with { Out = stdout, Error = stderr }, CancellationToken.None).RunAsync(args);
        return new Captured((int)exit, stdout.ToString(), stderr.ToString());
    }

    // for code that still writes to Console directly. Console is global, so tests that use this are [NotInParallel("console")].
    // TUnit warns that swapping the writers can break its own logging; they are put back in the finally
#pragma warning disable TUnit0055
    public static async Task<Captured> CaptureAsync(Func<Task<int>> action)
    {
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        Console.SetOut(stdout);
        Console.SetError(stderr);
        try
        {
            var exit = await action();
            return new Captured(exit, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
#pragma warning restore TUnit0055
}
