using Orchestrate.Shared;
using Orchestrate.Shared.Assets;
using Orchestrate.Shared.Ownership;
using Orchestrate.Shared.Plan;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Features.InitProject;

// tools is --tools as typed. null means ask on a terminal
public sealed record InitProjectOptions(string? Tools, bool Apply);

// previews, or with --apply creates, the missing agent files in the current project. existing files are never touched
public sealed class InitProjectCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(InitProjectOptions options, CancellationToken ct)
    {
        var tools = ToolSelection.FromOptionOrPrompt(options.Tools, run.Env);
        var output = run.Env.Out;
        var project = run.Env.CurrentDirectory;
        var plan = ProjectPlan.For(tools, project, new WorkflowTemplates(new AssetStore()));
        if (!options.Apply)
        {
            output.WriteLine("Preview only. Re-run with --apply to create missing files.");
            foreach (var file in plan)
            {
                output.WriteLine(File.Exists(file.Destination) ? $"CONFLICT {file.Destination} (manual merge required)" : $"CREATE {file.Destination}");
            }
            return Task.FromResult(ExitCode.Success);
        }

        // project files are not tracked as cli-owned, so nothing is ever updated or removed later
        var mode = new ApplyMode(DryRun: false, Backup: false, OnlyMissing: true);
        var changed = new PlanApplier(output, run.Env.Clock).Apply(plan, StateDocument.Empty(), mode, trustedRoot: project);
        output.WriteLine($"Project initialization complete: {changed} file(s) created.");
        return Task.FromResult(ExitCode.Success);
    }
}
