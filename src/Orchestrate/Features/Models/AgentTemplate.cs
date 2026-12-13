using System.Text.RegularExpressions;
using Orchestrate.Shared;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Features.Models;

// what an agent definition looks like once models.conf is applied. null fields mean the template does not say
sealed record RenderedAgent(string? Text, string? Model, string? Effort, string? FileName);

static class AgentTemplate
{
    public static RenderedAgent Render(string tool, string role, Dictionary<string, string> config, AssetStore assets)
    {
        if (role == "orchestrator")
        {
            return new RenderedAgent(null, null, null, null);
        }

        var path = $"global/{tool}/agents/workflow{(tool == "codex" ? "_" : "-")}{role}{(tool == "codex" ? ".toml" : ".md")}.tmpl";
        var text = assets.ReadText(path);
        foreach (var (key, model) in config)
        {
            text = text.Replace($"@@{key}@@", model, StringComparison.Ordinal);
        }

        if (text.Contains("@@", StringComparison.Ordinal))
        {
            throw OrchestrateException.Usage($"Unresolved substitution in {path}.");
        }

        var fields = ReadFields(text, tool);
        if (fields.Model != config[ModelRoles.Key(tool, role)])
        {
            throw OrchestrateException.Usage($"Rendered model assignment mismatch in {path}.");
        }
        return new RenderedAgent(text, fields.Model, fields.Effort, Path.GetFileName(path[..^5]));
    }

    // codex templates are toml (key = value), claude ones are markdown with yaml front matter (key: value)
    public static (string? Model, string? Effort) ReadFields(string text, string tool)
    {
        if (tool == "claude")
        {
            text = text.Replace("\r\n", "\n");
            var end = text.StartsWith("---\n", StringComparison.Ordinal) ? text.IndexOf("\n---", 4, StringComparison.Ordinal) : -1;
            if (end < 0)
            {
                return (null, null);
            }
            text = text[4..end];
        }

        string? Field(string name)
        {
            var matches = Regex.Matches(text, $@"(?m)^\s*{name}\s*{(tool == "codex" ? "=" : ":")}\s*([^\r\n]+)$");
            if (matches.Count != 1)
            {
                return null;
            }

            var value = matches[0].Groups[1].Value.Trim();
            if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            {
                return value[1..^1];
            }
            return tool == "claude" && ModelAssignments.ModelId().IsMatch(value) ? value : null;
        }
        return (Field("model"), Field(tool == "codex" ? "model_reasoning_effort" : "effort"));
    }
}
