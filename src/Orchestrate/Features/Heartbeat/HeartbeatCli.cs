using Orchestrate.Cli;
using Orchestrate.Shared;
using XenoAtom.CommandLine;

namespace Orchestrate.Features.Heartbeat;

// the `heartbeat` command family. one command takes the verb as its first word and every flag any verb
// accepts, then checks them with the legacy rules, so error text stays what callers already parse
public static class HeartbeatCli
{
    const string DESCRIPTION = "Record and read the live state of a long-running run (verbs: init, event, status, ...)";

    public static Command Create(CliEnvironment env, CancellationToken ct, Action<ExitCode> setResult) =>
        Create(env, ct, setResult, DashboardFile.EmbeddedTemplate);

    internal static Command Create(CliEnvironment env, CancellationToken ct, Action<ExitCode> setResult, Func<byte[]> dashboardTemplate)
    {
        var context = new HeartbeatContext(env, ct, dashboardTemplate);
        var flags = new List<(string Key, string Value)>();
        var helpRequested = false;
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
        command.Add("h|?|help", "Show help for heartbeat, or for one verb: heartbeat <verb> --help", (string? _) => helpRequested = true);
        command.Add("<>", "The verb to run, then its flags");
        foreach (var (name, takesValue) in VerbRules.AllFlags)
        {
            var flag = name;
            if (takesValue)
            {
                command.Add($"{flag}=", $"--{flag}, see heartbeat <verb> --help", (string? value) => flags.Add((flag, value ?? "")), hidden: true);
            }
            else
            {
                command.Add(flag, $"--{flag}, see heartbeat <verb> --help", (string? _) => flags.Add((flag, "")), hidden: true);
            }
        }

        command.Add("");
        foreach (var line in HelpRenderer.OverviewBody())
        {
            command.Add(line);
        }

        command.Add((_, words) =>
        {
            try
            {
                var exit = Dispatch(context, words, flags, helpRequested);
                setResult((ExitCode)exit);
                return ValueTask.FromResult(exit);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                setResult(ExitCode.Usage);
                throw;
            }
            // kept from previous implementation: file system failures were reported like bad input, exit 2
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                setResult(ExitCode.Usage);
                throw OrchestrateException.Usage(e.Message);
            }
        });
        return command;
    }

    static int Dispatch(HeartbeatContext ctx, string[] words, List<(string Key, string Value)> flags, bool helpRequested)
    {
        var verb = words.Length > 0 ? words[0] : null;
        if (verb is null)
        {
            // kept from previous implementation: a flag where the verb belongs is read as the verb
            if (flags.Count > 0 && !helpRequested)
            {
                throw new ArgumentException($"Unknown heartbeat action '--{flags[0].Key}'.");
            }

            WriteLines(ctx, HelpRenderer.Overview());
            return 0;
        }

        if (!VerbRules.IsVerb(verb))
        {
            throw new ArgumentException($"Unknown heartbeat action '{verb}'.");
        }

        if (helpRequested)
        {
            WriteLines(ctx, HelpRenderer.ForVerb(VerbHelpCatalog.For(verb)));
            return 0;
        }

        return HeartbeatRunner.Run(ctx, verb, HeartbeatArgs.Build(verb, words[1..], flags));
    }

    static void WriteLines(HeartbeatContext ctx, IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            ctx.Env.Out.WriteLine(line);
        }
    }
}
