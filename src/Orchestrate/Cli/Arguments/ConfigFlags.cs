using Orchestrate.Shared;

namespace Orchestrate.Cli.Arguments;

// the flags every config command accepts. kept from previous implementation: all of them are accepted
// on every command and anything else is "Unknown option '<arg>'.", so parsing stays hand-written and byte-identical
public sealed class ConfigFlags
{
    public string? Tools { get; private set; }

    public bool DryRun { get; private set; }

    public bool Backup { get; private set; }

    public bool Apply { get; private set; }

    public bool Print { get; private set; }

    public bool HelpRequested { get; private set; }

    public static ConfigFlags Parse(string[] args)
    {
        var result = new ConfigFlags();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--tools")
            {
                // kept from previous implementation: --tools takes the next argument whatever it looks like
                if (++i >= args.Length)
                {
                    throw OrchestrateException.Usage("--tools requires a value.");
                }
                result.Tools = args[i];
            }
            else if (arg.StartsWith("--tools=", StringComparison.Ordinal))
            {
                result.Tools = arg["--tools=".Length..];
            }
            else if (arg == "--dry-run")
            {
                result.DryRun = true;
            }
            else if (arg == "--backup")
            {
                result.Backup = true;
            }
            else if (arg == "--apply")
            {
                result.Apply = true;
            }
            else if (arg == "--print")
            {
                result.Print = true;
            }
            // kept from previous implementation: --help after any other flag was an unknown option, and that error stays
            else if (i == 0 && arg is "--help" or "-h")
            {
                result.HelpRequested = true;
                return result;
            }
            else
            {
                throw OrchestrateException.Usage($"Unknown option '{arg}'.");
            }
        }
        return result;
    }
}
