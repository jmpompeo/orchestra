using Orchestrate.Cli;

namespace Orchestrate.Shared.Tools;

public static class ToolSelection
{
    public static Tool Parse(string value)
    {
        if (string.Equals(value, "all", StringComparison.OrdinalIgnoreCase))
        {
            return Tool.All;
        }

        var result = Tool.None;
        foreach (var item in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            result |= item.ToLowerInvariant() switch
            {
                "codex" => Tool.Codex,
                "claude" => Tool.Claude,
                "cursor" => Tool.Cursor,
                _ => throw OrchestrateException.Usage($"Unknown tool '{item}'. Use codex, claude, cursor, or all."),
            };
        }

        if (result == Tool.None)
        {
            throw OrchestrateException.Usage("At least one tool is required.");
        }
        return result;
    }

    // --tools wins, otherwise ask on a terminal. kept from previous implementation: the prompt text and its [l]aude typo
    public static Tool FromOptionOrPrompt(string? tools, CliEnvironment env)
    {
        if (tools is not null)
        {
            return Parse(tools);
        }

        if (env.StdinRedirected)
        {
            throw OrchestrateException.Usage("Automated use requires --tools codex,claude,cursor (or all).");
        }

        env.Out.Write("Install for [c]odex, [l]aude, curs[o]r, or [a]ll (comma-separated): ");
        var answer = env.In.ReadLine()?.Trim().ToLowerInvariant() ?? "";
        var expanded = string.Join(',', answer.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(item => item switch
        {
            "c" or "codex" => "codex",
            "l" or "claude" => "claude",
            "o" or "cursor" => "cursor",
            "a" or "all" => "all",
            _ => item,
        }));
        return Parse(expanded);
    }
}
