using Orchestrate.Shared;
using Orchestrate.Shared.Assets;
using Orchestrate.Shared.Plan;

namespace Orchestrate.Features.CursorRules;

public sealed record CursorRulesOptions(bool Print);

// prints the rules to paste into Cursor's user rules, since Cursor has no global config file to install to
public sealed class CursorRulesCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(CursorRulesOptions options, CancellationToken ct)
    {
        if (!options.Print)
        {
            throw OrchestrateException.Usage("cursor-rules requires --print.");
        }

        var templates = new WorkflowTemplates(new AssetStore());
        var text = templates.RenderWorkflowPolicy(templates.Assets.ReadText("global/cursor/USER_RULES.md"));
        var start = text.IndexOf("```", StringComparison.Ordinal);
        var end = start >= 0 ? text.IndexOf("```", start + 3, StringComparison.Ordinal) : -1;
        run.Env.Out.WriteLine(start >= 0 && end > start ? text[(text.IndexOf('\n', start) + 1)..end].Trim() : text.Trim());
        return Task.FromResult(ExitCode.Success);
    }
}
