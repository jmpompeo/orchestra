namespace Orchestrate.Features.Heartbeat;

// the legacy flag scan, kept check for check so the first problem and its text stay what callers parse.
// every flag is `--name value` or `--name=value`, except --replace which takes none
static class OptionParser
{
    const string PREFIX = "--";

    public static Dictionary<string, string> Parse(IReadOnlyList<string> args)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < args.Count; i++)
        {
            var option = args[i];
            if (!option.StartsWith(PREFIX, StringComparison.Ordinal) || option.Length == PREFIX.Length)
            {
                throw new ArgumentException($"Unexpected argument '{option}'.");
            }

            if (option == $"{PREFIX}{VerbRules.REPLACE}")
            {
                if (!result.TryAdd(VerbRules.REPLACE, "true"))
                {
                    throw new ArgumentException("Duplicate --replace option.");
                }

                continue;
            }

            var equals = option.IndexOf('=');
            var key = equals >= 0 ? option[2..equals] : option[2..];
            if (key == VerbRules.REPLACE)
            {
                throw new ArgumentException("--replace takes no value.");
            }

            string value;
            if (equals >= 0)
            {
                value = option[(equals + 1)..];
            }
            else
            {
                i++;
                value = i < args.Count ? args[i] : throw new ArgumentException($"--{key} requires a value.");
            }

            if (value.Length == 0 || (equals < 0 && value.StartsWith(PREFIX, StringComparison.Ordinal)))
            {
                throw new ArgumentException($"--{key} requires a value.");
            }

            if (!result.TryAdd(key, value))
            {
                throw new ArgumentException($"Duplicate --{key} option.");
            }
        }

        return result;
    }
}
