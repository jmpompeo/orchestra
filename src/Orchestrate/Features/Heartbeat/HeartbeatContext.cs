using Orchestrate.Cli;

namespace Orchestrate.Features.Heartbeat;

// what every verb needs from the outside: stdio and the clock come from the environment, never from Console
sealed record HeartbeatContext(CliEnvironment Env, CancellationToken Ct, Func<byte[]> DashboardTemplate)
{
    public DateTimeOffset Now => Env.Clock.GetUtcNow();
}
