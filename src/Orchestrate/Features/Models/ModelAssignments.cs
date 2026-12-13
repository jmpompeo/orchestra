using System.Text.RegularExpressions;
using Orchestrate.Shared;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Features.Models;

// a models.conf, parsed and checked against the agent templates it fills in
static partial class ModelAssignments
{
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:/-]*$")]
    public static partial Regex ModelId();

    public static Dictionary<string, string> Parse(string text, AssetStore assets)
    {
        var expected = ModelRoles.Tools.SelectMany(tool => ModelRoles.Roles.Select(role => ModelRoles.Key(tool, role))).ToHashSet(StringComparer.Ordinal);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var pair = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length != 2 || !expected.Contains(pair[0]) || !ModelId().IsMatch(pair[1]))
            {
                throw OrchestrateException.Usage($"Invalid models.conf assignment: {line}");
            }

            if (!result.TryAdd(pair[0], pair[1]))
            {
                throw OrchestrateException.Usage($"Duplicate model assignment: {pair[0]}");
            }
        }

        foreach (var key in expected)
        {
            if (!result.ContainsKey(key))
            {
                throw OrchestrateException.Usage($"Missing model assignment: {key}");
            }
        }

        // every template must render with these assignments, so a typo fails here and not after an install
        foreach (var tool in ModelRoles.Tools)
        {
            foreach (var role in ModelRoles.Roles.Where(role => role != "orchestrator"))
            {
                _ = AgentTemplate.Render(tool, role, result, assets);
            }
        }
        return result;
    }
}
