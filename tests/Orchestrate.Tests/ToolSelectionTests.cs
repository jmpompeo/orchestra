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
    public async Task The_prompt_marks_the_letter_that_selects_each_tool()
    {
        using var sandbox = Sandbox.Create();
        using var output = new StringWriter();

        ToolSelection.FromOptionOrPrompt(null, sandbox.Env(terminalInput: "a\n") with { Out = output });

        await Assert.That(output.ToString()).IsEqualTo("Install for [c]odex, c[l]aude, curs[o]r, or [a]ll (comma-separated): ");
    }

    [Test]
    [Arguments("c", Tool.Codex)]
    [Arguments("l", Tool.Claude)]
    [Arguments("o", Tool.Cursor)]
    [Arguments("a", Tool.All)]
    [Arguments("codex", Tool.Codex)]
    [Arguments("CLAUDE", Tool.Claude)]
    [Arguments(" Cursor ", Tool.Cursor)]
    [Arguments("all", Tool.All)]
    [Arguments("c,l", Tool.Codex | Tool.Claude)]
    [Arguments("codex, o", Tool.Codex | Tool.Cursor)]
    public async Task Every_prompt_answer_that_worked_still_works(string answer, Tool expected)
    {
        using var sandbox = Sandbox.Create();

        var tools = ToolSelection.FromOptionOrPrompt(null, sandbox.Env(terminalInput: answer + "\n"));

        await Assert.That(tools).IsEqualTo(expected);
    }

    [Test]
    public async Task Cursor_command_excludes_skill_front_matter_and_keeps_the_body()
    {
        var cursor = CursorCommandGenerator.FromSkill("demo", "---\nname: demo\n---\n\n# Workflow\n\nDo work.");

        await Check.That(!cursor.Contains("name: demo", StringComparison.Ordinal), "Cursor command excludes skill front matter");
        await Check.That(cursor.Contains("Do work.", StringComparison.Ordinal), "Cursor command retains skill body");
    }
}
