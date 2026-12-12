using Orchestrate.Features.InitProject;
using Orchestrate.Shared;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Tests;

public class ToolSelectionTests
{
    [Test]
    public async Task Tool_selection_parses_comma_separated_values()
    {
        await Check.That(ToolSelection.Parse("codex, cursor") == (Tool.Codex | Tool.Cursor), "tool selection parses comma-separated values");
    }

    [Test]
    public async Task All_selects_every_tool()
    {
        await Check.That(ToolSelection.Parse("all") == Tool.All, "all selects every tool");
        await Check.That(ToolSelection.Parse("ALL") == Tool.All, "all is case-insensitive");
    }

    [Test]
    public async Task An_unknown_tool_names_the_choices()
    {
        var error = await Assert.That(() => ToolSelection.Parse("vim")).Throws<OrchestrateException>();

        await Assert.That(error!.Message).IsEqualTo("Unknown tool 'vim'. Use codex, claude, cursor, or all.");
    }

    [Test]
    public async Task An_empty_selection_is_rejected()
    {
        var error = await Assert.That(() => ToolSelection.Parse("")).Throws<OrchestrateException>();

        await Assert.That(error!.Message).IsEqualTo("At least one tool is required.");
    }

    [Test]
    public async Task Cursor_command_excludes_skill_front_matter_and_keeps_the_body()
    {
        var cursor = CursorCommandGenerator.FromSkill("demo", "---\nname: demo\n---\n\n# Workflow\n\nDo work.");

        await Check.That(!cursor.Contains("name: demo", StringComparison.Ordinal), "Cursor command excludes skill front matter");
        await Check.That(cursor.Contains("Do work.", StringComparison.Ordinal), "Cursor command retains skill body");
    }
}
