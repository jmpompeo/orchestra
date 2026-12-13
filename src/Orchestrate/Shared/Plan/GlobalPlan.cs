using Orchestrate.Shared.Tools;

namespace Orchestrate.Shared.Plan;

// the files install puts in the user's home for the chosen tools, and uninstall looks for
public static class GlobalPlan
{
    public static IReadOnlyList<PlannedFile> For(Tool tools, string home, WorkflowTemplates templates)
    {
        var list = new List<PlannedFile>();
        if (tools.HasFlag(Tool.Codex))
        {
            templates.AddWorkflowAsset(list, "global/codex/AGENTS.md", Path.Combine(home, ".codex", "AGENTS.md"), mergeable: true);
            templates.AddTemplates(list, "global/codex/agents/", Path.Combine(home, ".codex", "agents"), ".toml.tmpl");
            AddSkills(list, templates, Path.Combine(home, ".agents", "skills"), claude: false);
        }

        if (tools.HasFlag(Tool.Claude))
        {
            templates.AddWorkflowAsset(list, "global/claude/CLAUDE.md", Path.Combine(home, ".claude", "CLAUDE.md"), mergeable: true);
            templates.AddTemplates(list, "global/claude/agents/", Path.Combine(home, ".claude", "agents"), ".md.tmpl");
            AddSkills(list, templates, Path.Combine(home, ".claude", "skills"), claude: true);
        }
        return list;
    }

    static void AddSkills(List<PlannedFile> list, WorkflowTemplates templates, string root, bool claude)
    {
        foreach (var path in templates.Assets.Paths.Where(x => x.StartsWith("skills/", StringComparison.Ordinal)))
        {
            var relative = path["skills/".Length..];
            // codex-only metadata lives under agents/
            if (claude && relative.Contains("/agents/", StringComparison.Ordinal))
            {
                continue;
            }
            templates.AddAsset(list, path, Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        }
    }
}
