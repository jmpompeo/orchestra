namespace Orchestrate.Features.Heartbeat;

// the flags of one heartbeat call, checked the way the legacy parser checked them
sealed class HeartbeatArgs
{
    readonly Dictionary<string, string> _options;

    HeartbeatArgs(Dictionary<string, string> options) => _options = options;

    // flags arrive in the order the user typed them. the first problem wins, like the old left to right scan
    public static HeartbeatArgs Build(string verb, IReadOnlyList<string> strayWords, IEnumerable<(string Key, string Value)> flags)
    {
        if (!VerbRules.IsVerb(verb))
        {
            throw new ArgumentException($"Unknown heartbeat action '{verb}'.");
        }

        if (strayWords.Count > 0)
        {
            throw new ArgumentException($"Unexpected argument '{strayWords[0]}'.");
        }

        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in flags)
        {
            if (key == VerbRules.REPLACE)
            {
                if (!options.TryAdd(key, "true"))
                {
                    throw new ArgumentException("Duplicate --replace option.");
                }

                continue;
            }

            if (value.Length == 0)
            {
                throw new ArgumentException($"--{key} requires a value.");
            }

            if (!options.TryAdd(key, value))
            {
                throw new ArgumentException($"Duplicate --{key} option.");
            }
        }

        var allowed = VerbRules.AllowedFlags(verb);
        foreach (var key in options.Keys)
        {
            if (!allowed.Contains(key, StringComparer.Ordinal))
            {
                throw new ArgumentException($"--{key} is not valid for heartbeat {verb}.");
            }
        }

        return new HeartbeatArgs(options);
    }

    public bool Has(string key) => _options.ContainsKey(key);

    public bool TryGet(string key, out string value) => _options.TryGetValue(key, out value!);

    public string? Get(string key) => _options.GetValueOrDefault(key);

    public string Require(string key) =>
        _options.TryGetValue(key, out var value) ? value : throw new ArgumentException($"--{key} is required.");

    public int PositiveInt(string key) =>
        int.TryParse(Require(key), out var value) && value > 0 ? value : throw new ArgumentException($"--{key} must be a positive integer.");

    public long PositiveLong(string key) =>
        long.TryParse(Require(key), out var value) && value > 0 ? value : throw new ArgumentException($"--{key} must be a positive integer.");

    public long NonnegativeLong(string key) =>
        long.TryParse(Require(key), out var value) && value >= 0 ? value : throw new ArgumentException($"--{key} must be a nonnegative integer.");
}
