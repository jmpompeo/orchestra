namespace Orchestrate.Features.Heartbeat;

// turns the help data into lines. plain text, no escape bytes, so it reads the same in a terminal and a pipe
static class HelpRenderer
{
    const int FLAG_COLUMN = 28;
    const string INDENT = "  ";
    const string EXIT_CODES = "Exit codes: 0 ok, 2 invalid input or a refused action (the message is on stderr).";

    public static readonly string[] OverviewIntro =
    [
        "orchestrate heartbeat: record and read the live state of one long-running agent run",
        "",
        "A run directory (--dir) holds one run: heartbeat.js (the state, loaded by the dashboard),",
        "dashboard.html (the local page that renders it) and a lock file. Create it once with",
        "init, then every other verb reads or updates it.",
    ];

    public const string OVERVIEW_USAGE = "orchestrate heartbeat <verb> --dir PATH [options]";

    // the verb list and what follows it. the root app shows this under its own usage line
    public static IReadOnlyList<string> OverviewBody()
    {
        var lines = new List<string> { "Verbs:" };
        var width = VerbHelpCatalog.All.Max(v => v.Verb.Length) + 2;
        lines.AddRange(VerbHelpCatalog.All.Select(v => $"{INDENT}{v.Verb.PadRight(width)}{v.Summary.TrimEnd('.')}"));
        lines.Add("");
        lines.Add("Examples:");
        lines.Add($"{INDENT}orchestrate heartbeat init --dir /work/runs/api-cleanup --run-id api-cleanup --total-tasks 6 --time-budget-minutes 120 --stale-after-seconds 600");
        lines.Add($"{INDENT}orchestrate heartbeat status --dir /work/runs/api-cleanup");
        lines.Add($"{INDENT}orchestrate heartbeat <verb> --help   flags, units and examples for one verb");
        lines.Add("");
        lines.Add(EXIT_CODES);
        return lines;
    }

    public static IReadOnlyList<string> Overview()
    {
        var lines = new List<string>(OverviewIntro) { "", $"Usage: {OVERVIEW_USAGE}", $"       orchestrate heartbeat <verb> --help", "" };
        lines.AddRange(OverviewBody());
        return lines;
    }

    public static IReadOnlyList<string> ForVerb(VerbHelp help)
    {
        var lines = new List<string>
        {
            $"orchestrate heartbeat {help.Verb}: {help.Summary}",
            "",
            $"Usage: {help.UsageLine}",
            "",
            "Flags:",
        };
        foreach (var flag in help.Flags)
        {
            var label = $"{INDENT}{flag.Usage}";
            var text = $"{(flag.Required ? "required" : "optional")}. {flag.Meaning}";
            lines.Add(label.Length >= FLAG_COLUMN ? $"{label}  {text}" : label.PadRight(FLAG_COLUMN) + text);
        }

        lines.Add("");
        lines.Add($"Reads from stdin: {help.Stdin}");
        lines.Add($"Writes: {help.Writes}");
        lines.Add($"Prints: {help.Prints}");
        if (help.Notes is not null)
        {
            lines.Add("");
            lines.Add(help.Notes);
        }

        lines.Add("");
        lines.Add("Examples:");
        lines.AddRange(help.Examples.Select(example => $"{INDENT}{example}"));
        lines.Add("");
        lines.Add(EXIT_CODES);
        return lines;
    }
}
