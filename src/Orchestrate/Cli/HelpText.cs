namespace Orchestrate.Cli;

// one command as the help shows it: flags with what they do, then notes and examples as plain lines
public sealed record CommandSpec(string Name, string Summary, (string Prototype, string Description)[] Options, string[] Body);

// everything --help prints, kept apart from the wiring. written from the behavior of each command
public static class HelpText
{
    public const string BLANK = "";

    public const string DESCRIPTION =
        "Installs and maintains Orchestra, a portable AI engineering workflow (skills, subagent definitions and shared policy) for Codex, Claude Code and Cursor. It tracks what it wrote, so it never overwrites a file you changed.";

    const string EXIT_CODES = "Exit codes: 0 ok, 2 error or bad usage (the message is on stderr as 'Error: <message>').";

    public static readonly string[] RootFooter =
    [
        BLANK,
        "Examples:",
        .. Examples(
            ("orchestrate install --tools claude --dry-run", "preview what install would write"),
            ("orchestrate install --tools codex,claude", "install for Codex and Claude Code"),
            ("orchestrate init-project --tools claude --apply", "create CLAUDE.md and docs/ in this project"),
            ("orchestrate uninstall --tools claude", "remove only files you left unchanged")),
        BLANK,
        EXIT_CODES,
        "More: orchestrate help <command>",
    ];

    public static readonly CommandSpec[] Commands =
    [
        new("install", "Install the workflow into your home directory",
            [
                ("tools=", "Install for {TOOLS}: codex, claude, cursor (comma-separated) or all. Asked on a terminal, required in scripts"),
                ("dry-run", "Print what would change and write nothing"),
                ("backup", "Replace a file you changed, moving yours to <file>.backup.<timestamp>"),
            ],
            [
                "Writes ~/.codex and ~/.agents/skills for Codex, and ~/.claude for Claude Code.",
                "It never overwrites a file you changed: it prints CONFLICT and leaves it alone.",
                "--backup is the opt-in to replace one, and it keeps your copy next to it.",
                "An existing CLAUDE.md or AGENTS.md keeps your text. The CLI appends one block between",
                "the <!-- orchestra:begin --> and <!-- orchestra:end --> lines and only ever edits inside it.",
                "What it wrote is recorded in a state file (see status), which is how uninstall knows.",
                "Cursor has no global config, so use init-project or cursor-rules for it.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate install --tools claude --dry-run", "preview, writes nothing"),
                    ("orchestrate install --tools codex,claude", "install for both"),
                    ("orchestrate install --tools all --backup", "also replace files you edited")),
                BLANK,
                EXIT_CODES,
            ]),
        new("uninstall", "Remove the files install wrote, keeping any you changed",
            [
                ("tools=", "Remove for {TOOLS}: codex, claude or codex,claude. Required"),
                ("dry-run", "Print what would be removed and remove nothing"),
            ],
            [
                "A file is removed only while it still matches what the CLI wrote. A changed one is",
                "printed as PRESERVE and left alone. In CLAUDE.md or AGENTS.md only the managed block",
                "goes, and the file goes too when it held nothing else.",
                "Project files made by init-project are never touched, and Cursor has nothing to remove.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate uninstall --tools claude --dry-run", "list what would be removed"),
                    ("orchestrate uninstall --tools codex,claude", "remove both")),
                BLANK,
                EXIT_CODES,
            ]),
        new("status", "Show the state file and how many files the CLI owns per tool", [],
            [
                "Read-only. Prints the state file path, then how many files are tracked for Codex and Claude.",
                BLANK,
                "Examples:",
                .. Examples(("orchestrate status", "see what install has recorded")),
                BLANK,
                EXIT_CODES,
            ]),
        new("doctor", "Show the paths the CLI uses and the skills it bundles", [],
            [
                "Home is AGENT_HARNESS_HOME, else your user profile. The state file is",
                "AGENT_HARNESS_STATE_HOME/state.json, else %LOCALAPPDATA%\\agent-harness\\state.json on Windows,",
                "else $XDG_STATE_HOME (or ~/.local/state)/agent-harness/state.json.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate doctor", "check where install would write"),
                    ("AGENT_HARNESS_HOME=/tmp/h orchestrate doctor", "try a scratch home")),
                BLANK,
                EXIT_CODES,
            ]),
        new("init-project", "Create the agent files in the current project (preview until --apply)",
            [
                ("tools=", "Create files for {TOOLS}: codex, claude, cursor or all. Asked on a terminal, required in scripts"),
                ("apply", "Create the files. Without it the command only previews"),
            ],
            [
                "Run it from the project root. The preview prints CREATE or CONFLICT per file, writes nothing.",
                "--apply creates only missing files. One that already exists is a CONFLICT and is never",
                "edited, so merge it by hand.",
                "Every tool gets docs/agent-context.md, docs/harness-evolution.md and",
                "docs/approved-fixtures/README.md. Codex adds AGENTS.md, Claude adds CLAUDE.md, and",
                "Cursor adds .cursor/rules, .cursor/commands and .cursor/orchestra.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate init-project --tools claude", "preview, writes nothing"),
                    ("orchestrate init-project --tools codex,claude --apply", "create the files"),
                    ("orchestrate init-project --tools cursor --apply", "create the .cursor files")),
                BLANK,
                EXIT_CODES,
            ]),
        new("cursor-rules", "Print the rules to paste into Cursor's user rules",
            [("print", "Print the rules to stdout. Required")],
            [
                "Cursor has no global config file to install into, so paste the output into its user rules.",
                BLANK,
                "Examples:",
                .. Examples(("orchestrate cursor-rules --print", "print the rules")),
                BLANK,
                EXIT_CODES,
            ]),
        new("update", "Replace this executable with the latest release",
            [("dry-run", "Say what would happen and download nothing")],
            [
                "Downloads orchestrate-<rid>.zip and SHA256SUMS anonymously from the latest GitHub release,",
                "checks the SHA-256, then replaces this executable. A failed download or checksum replaces",
                "nothing. Update never changes configuration: run install --dry-run afterwards to preview it.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate update --dry-run", "show the plan, no network"),
                    ("orchestrate update", "update this executable")),
                BLANK,
                EXIT_CODES,
            ]),
        new("skill", "Print the agent skill (SKILL.md) for this CLI", [],
            [
                "The skill teaches an agent every command. Save it where your agent reads skills.",
                BLANK,
                "Examples:",
                .. Examples(("orchestrate skill > ~/.claude/skills/orchestrate/SKILL.md", "install it for Claude Code")),
                BLANK,
                EXIT_CODES,
            ]),
    ];

    public static readonly CommandSpec Models = new("models", "Compare model assignments with installed agents (read-only)", [], []);

    public static readonly string[] ModelsBody =
    [
        BLANK,
        "Both subcommands are read-only: they write no files and never adopt a change.",
        "Supplied evidence and reports are unverified, and token totals never show which model ran.",
        BLANK,
        "Examples:",
        .. Examples(
            ("orchestrate models inspect --tool claude", "compare models.conf with ~/.claude/agents"),
            ("orchestrate models candidate --config next.conf", "check a proposed models.conf")),
        BLANK,
        EXIT_CODES,
    ];

    public static readonly CommandSpec[] ModelsCommands =
    [
        new("inspect", "Compare bundled models.conf, installed agents and evidence",
            [
                ("tool=", "Inspect {TOOL}: codex or claude. Required"),
                ("evidence=", "A {FILE} of observations you collected, shown under each role"),
            ],
            [
                "Per role it prints the configured and rendered model, the installed agent file with any",
                "drift, then the evidence. The evidence file is a JSON object with an observations array.",
                "Each entry has tool, sessionId, role, source, stage, model and an optional effort. stage",
                "is selected, requested or runtime-reported, and a missing effort shows as unavailable.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate models inspect --tool claude", "compare models.conf with ~/.claude/agents"),
                    ("orchestrate models inspect --tool codex --evidence run.json", "add what a run reported")),
                BLANK,
                EXIT_CODES,
            ]),
        new("candidate", "Check a proposed models.conf against the bundled one",
            [
                ("config=", "The proposed {FILE}. Required"),
                ("tool=", "Check only {TOOL}: codex or claude"),
                ("results=", "An evaluate-efficiency v1 report {FILE} to print alongside"),
            ],
            [
                "Prints which assignments changed and whether every agent template still renders.",
                "A pass is static: it does not prove the model exists at runtime or is any better.",
                BLANK,
                "Examples:",
                .. Examples(
                    ("orchestrate models candidate --config next.conf", "diff against the bundled file"),
                    ("orchestrate models candidate --config next.conf --tool codex", "check Codex only")),
                BLANK,
                EXIT_CODES,
            ]),
    ];

    // aligns the notes, so every example block reads as two columns
    static string[] Examples(params (string Command, string Note)[] examples)
    {
        var width = examples.Max(example => example.Command.Length) + 3;
        return [.. examples.Select(example => $"  {example.Command.PadRight(width)}{example.Note}")];
    }
}
