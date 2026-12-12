namespace Orchestrate.Features.Heartbeat;

// one flag in a verb's help: the usage fragment, whether it must be given, and what it means
sealed record FlagHelp(string Usage, bool Required, string Meaning);

// everything `heartbeat <verb> --help` prints, as data
sealed record VerbHelp(
    string Verb,
    string Summary,
    string UsageLine,
    FlagHelp[] Flags,
    string Stdin,
    string Writes,
    string Prints,
    string[] Examples,
    string? Notes = null);
