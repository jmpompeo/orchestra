using Orchestrate.Features.CursorRules;
using Orchestrate.Features.Doctor;
using Orchestrate.Features.Heartbeat;
using Orchestrate.Features.InitProject;
using Orchestrate.Features.Install;
using Orchestrate.Features.Models;
using Orchestrate.Features.Skill;
using Orchestrate.Features.Status;
using Orchestrate.Features.Uninstall;
using Orchestrate.Features.Update;
using Orchestrate.Shared;

namespace Orchestrate.Cli.Arguments;

public delegate Task<ExitCode> RouteAction(RunContext run, CancellationToken ct);

// what to hand the parser (ParserArgs) and what to run afterwards. Run is null when the parser itself
// does the work: help and version
public sealed record Route(string[] ParserArgs, RouteAction? Run = null)
{
    const string ROOT_HELP = "--help";

    static readonly string[] InspectOptions = ["--tool", "--evidence"];
    static readonly string[] CandidateOptions = ["--tool", "--config", "--results"];

    // an unknown command is reported before any flag problem, so `nope --bad` is the unknown command
    public static Route From(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            return new Route([ROOT_HELP]);
        }

        if (args[0] == "help")
        {
            // kept from previous implementation: any `help ...` is the root help. a known command after it
            // prints that command's help (the one planned upgrade), whatever follows
            return args.Length > 1 && IsHelpTopic(args[1]) ? new Route(["help", args[1]]) : new Route([ROOT_HELP]);
        }

        if (args is ["--version"])
        {
            return new Route(args);
        }

        var command = args[0].ToLowerInvariant();
        if (command == "heartbeat")
        {
            return HeartbeatRoute.From(args[1..]);
        }

        if (command == "models")
        {
            return Models(args[1..]);
        }

        var rest = args[1..];
        if (!IsCommand(command))
        {
            // kept from previous implementation: --help right after an unknown command is the root help
            if (rest.Length > 0 && IsHelpWord(rest[0]))
            {
                return new Route([ROOT_HELP]);
            }

            throw OrchestrateException.Usage(UnknownCommandMessage(args[0]));
        }

        if (rest.Any(IsHelpWord))
        {
            // config commands take no value that could be a help word, so help anywhere is help
            return new Route([command, ROOT_HELP]);
        }

        var flags = ConfigFlags.Parse(rest, Accepted(command));

        RouteAction action = command switch
        {
            "install" => (run, ct) => new InstallCommand(run).RunAsync(new InstallOptions(flags.Tools, flags.DryRun, flags.Backup), ct),
            "status" => (run, ct) => new StatusCommand(run).RunAsync(new StatusOptions(), ct),
            "doctor" => (run, ct) => new DoctorCommand(run).RunAsync(new DoctorOptions(), ct),
            "uninstall" => (run, ct) => new UninstallCommand(run).RunAsync(new UninstallOptions(flags.Tools, flags.DryRun), ct),
            "init-project" => (run, ct) => new InitProjectCommand(run).RunAsync(new InitProjectOptions(flags.Tools, flags.Apply), ct),
            "cursor-rules" => (run, ct) => new CursorRulesCommand(run).RunAsync(new CursorRulesOptions(flags.Print), ct),
            "update" => (run, ct) => new UpdateCommand(run).RunAsync(new UpdateOptions(flags.DryRun), ct),
            "skill" => (run, ct) => new SkillCommand(run).RunAsync(new SkillOptions(), ct),
            _ => throw new InvalidOperationException($"{command} is a config command with no action"),
        };
        return new Route([command], action);
    }

    // what each command reads, and so all it accepts
    static ConfigOption Accepted(string command) => command switch
    {
        "install" => ConfigOption.Tools | ConfigOption.DryRun | ConfigOption.Backup,
        "uninstall" => ConfigOption.Tools | ConfigOption.DryRun,
        "init-project" => ConfigOption.Tools | ConfigOption.Apply,
        "cursor-rules" => ConfigOption.Print,
        "update" => ConfigOption.DryRun,
        _ => ConfigOption.None,
    };

    static bool IsHelpWord(string word) => word is "--help" or "-h";

    static bool IsHelpTopic(string topic) => IsCommand(topic) || topic is "models" or "heartbeat";

    static bool IsCommand(string command) => CommandNames.Config.Contains(command);

    // the name is echoed as typed. matching is case-insensitive, so only the suggestion is lowercase
    static string UnknownCommandMessage(string typed)
    {
        var closest = CommandNames.Closest(typed);
        var didYouMean = closest is null ? "" : $" Did you mean '{closest}'?";
        return $"Unknown command '{typed}'.{didYouMean} Run orchestrate --help.";
    }

    static Route Models(string[] args)
    {
        if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
        {
            return new Route(["models", ROOT_HELP]);
        }

        var inspect = args[0] == "inspect";
        if (!inspect && args[0] != "candidate")
        {
            throw OrchestrateException.Usage($"Unknown models command '{args[0]}'.");
        }

        // as with the config commands, a help word anywhere wins, even where an option's value would have been
        if (args[1..].Any(IsHelpWord))
        {
            return new Route(["models", args[0], ROOT_HELP]);
        }

        var flags = ModelsFlags.Parse(args[1..], inspect ? InspectOptions : CandidateOptions);

        RouteAction action = inspect
            ? (run, ct) => new ModelsInspectCommand(run).RunAsync(new ModelsInspectOptions(flags["--tool"], flags["--evidence"]), ct)
            : (run, ct) => new ModelsCandidateCommand(run).RunAsync(new ModelsCandidateOptions(flags["--config"], flags["--tool"], flags["--results"]), ct);
        return new Route(["models", args[0]], action);
    }
}
