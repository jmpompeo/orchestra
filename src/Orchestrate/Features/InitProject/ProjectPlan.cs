using System.Text;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Plan;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Features.InitProject;

// the files init-project creates inside a project for the chosen tools
public static class ProjectPlan
{
    public static IReadOnlyList<PlannedFile> For(Tool tools, string project, WorkflowTemplates templates)
    {
        var list = new List<PlannedFile>();
        var assets = templates.Assets;

        void Add(string source, string destination)
        {
            if (!list.Any(file => PathRules.Comparer.Equals(file.Destination, destination)))
            {
                templates.AddAsset(list, source, destination);
            }
        }

        Add("project-template/docs/agent-context.md", Path.Combine(project, "docs", "agent-context.md"));
        Add("project-template/docs/harness-evolution.md", Path.Combine(project, "docs", "harness-evolution.md"));
        Add("project-template/docs/approved-fixtures/README.md", Path.Combine(project, "docs", "approved-fixtures", "README.md"));
        if (tools.HasFlag(Tool.Codex))
        {
            Add("project-template/AGENTS.md", Path.Combine(project, "AGENTS.md"));
        }

        if (tools.HasFlag(Tool.Claude))
        {
            Add("project-template/CLAUDE.md", Path.Combine(project, "CLAUDE.md"));
        }

        if (tools.HasFlag(Tool.Cursor))
        {
            templates.AddWorkflowAsset(list, "project-template/.cursor/rules/agentic-feature-workflow.mdc", Path.Combine(project, ".cursor", "rules", "agentic-feature-workflow.mdc"));
            foreach (var skill in assets.SkillNames)
            {
                var output = CursorCommandGenerator.FromSkill(skill, assets.ReadText($"skills/{skill}/SKILL.md"));
                list.Add(new PlannedFile($"generated Cursor command for {skill}", Path.Combine(project, ".cursor", "commands", skill + ".md"), Encoding.UTF8.GetBytes(output)));
            }

            Add("skills/prep/scripts/cursor-sdk-run.mjs", Path.Combine(project, ".cursor", "orchestra", "cursor-sdk-run.mjs"));
            foreach (var asset in assets.Paths.Where(path => path.StartsWith("skills/agentic-feature-delivery/scripts/", StringComparison.Ordinal)))
            {
                Add(asset, Path.Combine(project, ".cursor", "orchestra", Path.GetFileName(asset)));
            }
        }
        return list;
    }
}
