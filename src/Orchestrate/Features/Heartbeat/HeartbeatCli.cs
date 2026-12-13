using Orchestrate.Cli;
using Orchestrate.Cli.Arguments;
using Orchestrate.Shared;
using XenoAtom.CommandLine;

namespace Orchestrate.Features.Heartbeat;

// the `heartbeat` command as the parser sees it. it only prints help: HeartbeatRoute sends help requests here
// and checks every other call itself, so a malformed call never meets the parser's own error text. the parser
// is only handed the verb, then the route's action does the work
public static class HeartbeatCli
{
    const string DESCRIPTION = "Record and read the live state of a long-running run";

    public static Command Create(CliEnvironment env, Route route, Func<Route, ValueTask<int>> execute)
    {
        var command = new Command("heartbeat", DESCRIPTION)
        {
            new CommandUsage($"Usage: {HelpRenderer.OVERVIEW_USAGE}"),
        };
        foreach (var line in HelpRenderer.OverviewIntro.Skip(1))
        {
            command.Add(line);
        }

        command.Add("");
        command.Add("Options:");
        command.Add("h|?|help", "Show help for heartbeat, or for one verb: heartbeat <verb> --help", (string? _) => { });
        command.Add("<>", "The verb to run, then its flags");
        command.Add("");
        foreach (var line in HelpRenderer.OverviewBody())
        {
            command.Add(line);
        }

        command.Add((_, words) =>
        {
            if (route.Run is not null)
            {
                return execute(route);
            }

            var lines = words.Length == 0 ? HelpRenderer.Overview() : HelpRenderer.ForVerb(VerbHelpCatalog.For(words[0]));
            foreach (var line in lines)
            {
                env.Out.WriteLine(line);
            }

            return ValueTask.FromResult((int)ExitCode.Success);
        });
        return command;
    }
}
