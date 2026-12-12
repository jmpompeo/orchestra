using Orchestrate.Shared;

namespace Orchestrate.Cli.Arguments;

// the options of `models inspect` and `models candidate`. kept from previous implementation: only the
// space-separated form, a value may not start with "--", and a repeated option is an error
public sealed class ModelsFlags
{
    readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    public bool HelpRequested { get; private set; }

    public string? this[string name] => _values.GetValueOrDefault(name);

    public static ModelsFlags Parse(string[] args, string[] allowed)
    {
        var result = new ModelsFlags();
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--help" or "-h")
            {
                result.HelpRequested = true;
                return result;
            }

            if (!allowed.Contains(args[i]))
            {
                throw OrchestrateException.Usage($"Unknown models option '{args[i]}'.");
            }

            var name = args[i];
            if (++i >= args.Length || args[i].StartsWith("--", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(args[i]))
            {
                throw OrchestrateException.Usage($"{name} requires a value.");
            }

            if (!result._values.TryAdd(name, args[i]))
            {
                throw OrchestrateException.Usage($"Duplicate option '{name}'.");
            }
        }
        return result;
    }
}
