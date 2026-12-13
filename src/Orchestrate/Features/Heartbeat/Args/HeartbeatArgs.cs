namespace Orchestrate.Features.Heartbeat;

// the flags of one heartbeat call, parsed and checked the way the legacy parser did
sealed class HeartbeatArgs
{
    readonly Dictionary<string, string> _options;

    HeartbeatArgs(Dictionary<string, string> options) => _options = options;

    // the legacy order: the verb, then the whole flag scan, then which flags this verb accepts
    public static HeartbeatArgs Build(string verb, IReadOnlyList<string> flagWords)
    {
        if (!VerbRules.IsVerb(verb))
        {
            throw new ArgumentException($"Unknown heartbeat action '{verb}'.");
        }

        var options = OptionParser.Parse(flagWords);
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
