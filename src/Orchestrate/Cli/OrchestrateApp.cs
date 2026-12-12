using System.Runtime.InteropServices;
using Orchestrate.Cli.Arguments;
using Orchestrate.Features.Heartbeat;
using Orchestrate.Shared;
using XenoAtom.CommandLine;

namespace Orchestrate.Cli;

public sealed class OrchestrateApp(CliEnvironment env, CancellationToken ct)
{
    const int HELP_WIDTH = 100;
    const int HELP_OPTION_WIDTH = 28;

    ExitCode? _result;

    public async Task<ExitCode> RunAsync(string[] args)
    {
        try
        {
            var route = Route.From(args);
            var app = Build(route);
            var config = new CommandRunConfig(HELP_WIDTH, HELP_OPTION_WIDTH) { Out = env.Out, Error = env.Error };
            var parserExit = await app.RunAsync(route.ParserArgs, config);
            // the parser reports bad args as 1, which is our "failed"; commands always set _result
            return _result ?? (parserExit == 0 ? ExitCode.Success : ExitCode.Usage);
        }
        catch (OrchestrateException e)
        {
            return WriteError(e.Message, e.ExitCode);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // kept from previous implementation: every expected failure is "Error: <message>" and exit 2
            return WriteError(e.Message, ExitCode.Usage);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return WriteError("cancelled", ExitCode.Aborted);
        }
    }

    // the single error boundary: expected failures print one line, a stack trace means a bug
    ExitCode WriteError(string message, ExitCode exitCode)
    {
        env.Error.WriteLine($"Error: {message}");
        return exitCode;
    }

    CommandApp Build(Route route)
    {
        var app = new CommandApp(AppInfo.NAME)
        {
            new CommandUsage("Usage: {NAME} <command> [options]"),
            HelpText.BLANK,
            HelpText.DESCRIPTION,
            HelpText.BLANK,
            new HelpOption("h|help", "Show this message and exit"),
            new VersionOption($"{env.Version} ({RuntimeInformation.RuntimeIdentifier})", "version", "Show the version and runtime id and exit"),
            HelpText.BLANK,
        };

        foreach (var spec in HelpText.Commands)
        {
            app.Add(ConfigCommand(spec, route));
        }

        app.Add(ModelsCommand(route));
        app.Add(HeartbeatCli.Create(env, ct, code => _result = code));
        app.Add(Help(app));
        foreach (var line in HelpText.RootFooter)
        {
            app.Add(line);
        }
        return app;
    }

    // flags are parsed by Route so their errors stay byte-identical, the options declared here are what --help shows
    Command ConfigCommand(CommandSpec spec, Route route)
    {
        var command = Declare(new Command(spec.Name, spec.Summary), spec);
        command.Add(async (_, _) => await Execute(route));
        return command;
    }

    Command ModelsCommand(Route route)
    {
        var models = Declare(new Command(HelpText.Models.Name, HelpText.Models.Summary), HelpText.Models);
        foreach (var spec in HelpText.ModelsCommands)
        {
            var sub = Declare(new Command(spec.Name, spec.Summary), spec);
            sub.Add(async (_, _) => await Execute(route));
            models.Add(sub);
        }

        // the subcommand list prints where the first subcommand was added, so the notes follow it
        foreach (var line in HelpText.ModelsBody)
        {
            models.Add(line);
        }
        return models;
    }

    static Command Declare(Command command, CommandSpec spec)
    {
        command.Add(new CommandUsage());
        command.Add(HelpText.BLANK);
        command.Add(spec.Summary + ".");
        command.Add(HelpText.BLANK);
        foreach (var (prototype, description) in spec.Options)
        {
            command.Add(prototype, description, _ => { });
        }

        command.Add(new HelpOption("h|help", "Show this message and exit"));
        command.Add(HelpText.BLANK);
        foreach (var line in spec.Body)
        {
            command.Add(line);
        }
        return command;
    }

    async ValueTask<int> Execute(Route route)
    {
        _result = await route.Run!(new RunContext(env), ct);
        return (int)_result;
    }

    // `orchestrate help` is the root help, `orchestrate help <command>` is that command's --help
    Command Help(CommandApp app)
    {
        var target = new List<string>();
        return new Command("help", "Long help for a command, same as <command> --help")
        {
            new HelpOption(),
            { "<command>?", "Command name", target },
            (ctx, _) =>
            {
                _result = ExitCode.Success;
                if (target.Count == 0)
                {
                    app.ShowHelp(ctx.RunConfig);
                    return ValueTask.FromResult((int)_result);
                }

                var command = app.OfType<Command>().FirstOrDefault(c => c.Name == target[0])
                    ?? throw OrchestrateException.Usage($"Unknown command '{target[0]}'. Run orchestrate --help.");
                command.ShowHelp(ctx.RunConfig);
                return ValueTask.FromResult((int)_result);
            },
        };
    }
}
