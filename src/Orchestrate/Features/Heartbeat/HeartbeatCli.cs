using Orchestrate.Cli;
using Orchestrate.Shared;
using XenoAtom.CommandLine;

namespace Orchestrate.Features.Heartbeat;

// temporary stand-in so the app builds before the heartbeat port lands. the real HeartbeatCli replaces this file
public static class HeartbeatCli
{
    public static Command Create(CliEnvironment env, CancellationToken ct, Action<ExitCode> setResult)
    {
        var command = new Command("heartbeat", "Track a long-running agent run") { new HelpOption() };
        command.AddRemainder("Verb and options");
        command.Add((_, _) => throw OrchestrateException.Usage("heartbeat is not available in this build."));
        return command;
    }
}
