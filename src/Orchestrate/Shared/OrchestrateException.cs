namespace Orchestrate.Shared;

// an expected failure with a message the user can act on, never a stack trace
public sealed class OrchestrateException(string message, ExitCode exitCode = ExitCode.Failed) : Exception(message)
{
    public ExitCode ExitCode { get; } = exitCode;

    public static OrchestrateException Usage(string message) => new(message, ExitCode.Usage);
}
