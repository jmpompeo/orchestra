using Orchestrate.Shared;

namespace Orchestrate.Cli.Arguments;

// the flags of one config command. a flag the command does not use is "Unknown option '<arg>'.", the first one
// met wins, so parsing stays hand-written
public sealed class ConfigFlags
{
    public string? Tools { get; private set; }

    public bool DryRun { get; private set; }

    public bool Backup { get; private set; }

    public bool Apply { get; private set; }

    public bool Print { get; private set; }

    public static ConfigFlags Parse(string[] args, ConfigOption accepted)
    {
        var result = new ConfigFlags();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg == "--tools" && accepted.HasFlag(ConfigOption.Tools))
            {
                if (++i >= args.Length || args[i].StartsWith('-'))
                {
                    throw OrchestrateException.Usage("--tools requires a value.");
                }
                result.Tools = args[i];
            }
            else if (arg.StartsWith("--tools=", StringComparison.Ordinal) && accepted.HasFlag(ConfigOption.Tools))
            {
                result.Tools = arg["--tools=".Length..];
            }
            else if (arg == "--dry-run" && accepted.HasFlag(ConfigOption.DryRun))
            {
                result.DryRun = true;
            }
            else if (arg == "--backup" && accepted.HasFlag(ConfigOption.Backup))
            {
                result.Backup = true;
            }
            else if (arg == "--apply" && accepted.HasFlag(ConfigOption.Apply))
            {
                result.Apply = true;
            }
            else if (arg == "--print" && accepted.HasFlag(ConfigOption.Print))
            {
                result.Print = true;
            }
            else
            {
                throw OrchestrateException.Usage($"Unknown option '{arg}'.");
            }
        }
        return result;
    }
}
