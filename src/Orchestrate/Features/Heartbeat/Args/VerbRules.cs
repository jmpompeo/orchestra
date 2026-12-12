namespace Orchestrate.Features.Heartbeat;

// which flags each verb accepts. the lists are the legacy contract, a flag outside them is an error
static class VerbRules
{
    public static readonly string[] Verbs =
        ["init", "event", "report", "dashboard", "usage", "collect-codex", "collect-claude", "bind", "hook", "status"];

    public const string REPLACE = "replace";

    // every flag any verb takes, with whether it carries a value. the parser declares all of them on one
    // command so a flag meant for another verb reaches the legacy "is not valid for" message
    public static readonly (string Name, bool TakesValue)[] AllFlags =
    [
        ("dir", true), ("run-id", true), ("total-tasks", true), ("time-budget-minutes", true),
        ("stale-after-seconds", true), ("token-budget", true), ("task", true), ("status", true),
        ("reason", true), ("file", true), ("source", true), ("session-id", true), ("tokens-used", true),
        ("stream-id", true), ("port", true), ("expected-session-id", true), (REPLACE, false),
    ];

    public static bool IsVerb(string verb) => Verbs.Contains(verb, StringComparer.Ordinal);

    public static string[] AllowedFlags(string verb) => verb switch
    {
        "init" => ["dir", "run-id", "total-tasks", "time-budget-minutes", "stale-after-seconds", "token-budget"],
        "event" => ["dir", "task", "status", "reason", "total-tasks"],
        "report" => ["dir", "file", "source"],
        "usage" => ["dir", "source", "session-id", "tokens-used"],
        "collect-codex" => ["dir", "session-id", "stream-id"],
        "collect-claude" => ["dir", "session-id", "port"],
        "bind" => ["dir", "session-id", REPLACE, "expected-session-id"],
        _ => ["dir"],
    };
}
