using Orchestrate.Shared;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Ownership;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Features.Status;

public sealed record StatusOptions;

// shows where the state file is and how many files per tool the cli owns
public sealed class StatusCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(StatusOptions options, CancellationToken ct)
    {
        var state = new StateStore(run.Paths.StatePath).Load();
        var output = run.Env.Out;
        output.WriteLine($"State file: {run.Paths.StatePath}");
        foreach (var tool in new[] { Tool.Codex, Tool.Claude })
        {
            var root = run.Paths.ToolRoot(tool);
            var count = state.Files.Keys.Count(path => PathRules.IsUnder(path, root));
            output.WriteLine($"{tool}: {count} CLI-owned file(s) tracked at {root}");
        }
        output.WriteLine("Cursor: project-local only; run init-project in each project.");
        return Task.FromResult(ExitCode.Success);
    }
}
