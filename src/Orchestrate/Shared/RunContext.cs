using Orchestrate.Cli;

namespace Orchestrate.Shared;

// everything a command needs from the outside world, built once per run
public sealed class RunContext(CliEnvironment env)
{
    public CliEnvironment Env => env;

    public HarnessPaths Paths { get; } = HarnessPaths.From(env);
}
