using Orchestrate.Cli.Arguments;
using Orchestrate.Shared;

namespace Orchestrate.Features.Heartbeat;

// decides what `orchestrate heartbeat ...` does. help goes to the parser, everything else is checked here with
// the legacy rules, in the legacy order, so the first error is the one the previous release printed
static class HeartbeatRoute
{
    const string COMMAND = "heartbeat";
    const string HELP = "--help";
    const string SHORT_HELP = "-h";
    const string FLAG_PREFIX = "--";

    // args are everything after the word `heartbeat`
    public static Route From(string[] args)
    {
        // legacy treated only a leading --help/-h (or nothing) as help, which is still the overview
        if (args.Length == 0 || IsHelp(args[0]))
        {
            return new Route([COMMAND, HELP]);
        }

        var verb = args[0];
        if (!VerbRules.IsVerb(verb))
        {
            throw new ArgumentException($"Unknown heartbeat action '{verb}'.");
        }

        var flagWords = args[1..];
        if (AsksForHelp(flagWords))
        {
            return new Route([COMMAND, verb, HELP]);
        }

        var parsed = HeartbeatArgs.Build(verb, flagWords);
        return new Route([COMMAND, verb], (run, ct) =>
        {
            var context = new HeartbeatContext(run.Env, ct, DashboardFile.EmbeddedTemplate);
            return Task.FromResult((ExitCode)HeartbeatRunner.Run(context, verb, parsed));
        });
    }

    static bool IsHelp(string word) => word is HELP or SHORT_HELP;

    // a help word counts when the flag scan would reach it as a flag. the word after a `--name` that does not
    // start with `--` is that flag's value, so `--reason -h` records the text "-h"
    static bool AsksForHelp(string[] flagWords)
    {
        for (var i = 0; i < flagWords.Length; i++)
        {
            var word = flagWords[i];
            if (IsHelp(word))
            {
                return true;
            }

            var takesValue = word.StartsWith(FLAG_PREFIX, StringComparison.Ordinal)
                && word.Length > FLAG_PREFIX.Length
                && !word.Contains('=')
                && word != $"{FLAG_PREFIX}{VerbRules.REPLACE}";
            if (takesValue && i + 1 < flagWords.Length && !flagWords[i + 1].StartsWith(FLAG_PREFIX, StringComparison.Ordinal))
            {
                i++;
            }
        }

        return false;
    }
}
