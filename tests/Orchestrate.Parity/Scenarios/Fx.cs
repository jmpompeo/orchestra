using System.Text.RegularExpressions;

namespace Orchestrate.Parity;

// shared paths, texts and helpers for the scenario files
public static class Fx
{
    public const string BEGIN = "<!-- orchestra:begin -->";
    public const string END = "<!-- orchestra:end -->";
    public const string LEGACY_BLOCK = BEGIN + "\nlegacy managed text\n" + END;

    public const string CLAUDE_MD = "home/.claude/CLAUDE.md";
    public const string CODEX_MD = "home/.codex/AGENTS.md";
    public const string CLAUDE_SKILL = "home/.claude/skills/agentic-debugging/SKILL.md";
    public const string CODEX_SKILL = "home/.agents/skills/agentic-debugging/SKILL.md";
    public const string CLAUDE_AGENT = "home/.claude/agents/workflow-worker.md";
    public const string CODEX_AGENT = "home/.codex/agents/workflow_worker.toml";
    public const string STALE_CLAUDE_SKILL = "home/.claude/skills/old-skill/SKILL.md";
    public const string STALE_CODEX_SKILL = "home/.agents/skills/old-skill/SKILL.md";
    public const string HB_DIR = "{project}/run";
    public const string HB_FILE = "project/run/heartbeat.js";

    public static string[] Install(string tools, params string[] extra)
    {
        return ["install", "--tools", tools, .. extra];
    }

    public static string[] Uninstall(string tools, params string[] extra)
    {
        return ["uninstall", "--tools", tools, .. extra];
    }

    // rewrite the body of the managed block in place, keeping its separator metadata and line endings
    public static void ReplaceBlockBody(Sandbox sandbox, string rel, string body)
    {
        var text = sandbox.Read(rel);
        var begin = text.IndexOf(BEGIN, StringComparison.Ordinal);
        var end = text.IndexOf(END, StringComparison.Ordinal) + END.Length;
        var eol = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var metadata = Regex.Match(text[begin..end], @"<!-- orchestra:separator=\d -->\r?\n");
        sandbox.Write(rel, text[..begin] + BEGIN + eol + (metadata.Success ? metadata.Value : "") + body + eol + END + text[end..]);
    }

    // make a tracked file look like an older install: new content, state hash updated to match
    public static void AgeOwnedFile(Sandbox sandbox, string rel, string oldContent)
    {
        sandbox.Write(rel, oldContent);
        sandbox.TrackInState(rel, sandbox.Sha(rel));
    }
}
