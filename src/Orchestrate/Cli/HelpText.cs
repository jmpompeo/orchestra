namespace Orchestrate.Cli;

// copy-pasteable examples for agents, kept apart from the wiring
static class HelpText
{
    const string EXIT_CODES = "Exit codes: 0 ok, 1 failed, 2 usage, 3 cancelled, 4 declined";

    public static readonly string[] RootExamples =
    [
        "Examples:",
        "  orchestrate stats .",
        "  orchestrate stats src --json",
        "  orchestrate stats . --limit 0 --agent",
        "  orchestrate skill > ~/.claude/skills/orchestrate/SKILL.md",
        "",
        EXIT_CODES,
        "More: orchestrate help <command>",
    ];

    static readonly Dictionary<string, string[]> CommandExamples = new()
    {
        ["stats"] =
        [
            "orchestrate stats .                 largest 20 files, human output",
            "orchestrate stats src --json        one json object, relative paths, sorted",
            "orchestrate stats . --limit 0       list every file",
        ],
        ["doctor"] = ["orchestrate doctor                  check dotnet and git, exit 1 on a problem",
            "orchestrate doctor --json           one json line per check, then a done line"],
        ["skill"] = ["orchestrate skill > ~/.claude/skills/orchestrate/SKILL.md"],
        ["help"] = ["orchestrate help stats"],
    };

    // appended under a command's flags, so `orchestrate stats --help` ends with things to paste
    public static IEnumerable<string> CommandHelp(string command)
    {
        if (!CommandExamples.TryGetValue(command, out var lines))
        {
            yield break;
        }

        yield return "";
        yield return "Examples:";
        foreach (var line in lines)
        {
            yield return $"  {line}";
        }

        yield return "";
        yield return EXIT_CODES;
    }
}
