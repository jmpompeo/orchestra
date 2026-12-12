using Orchestrate.Shared;
using Orchestrate.Shared.Assets;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Ownership;
using Orchestrate.Shared.Plan;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Features.Install;

// tools is --tools as typed. null means ask on a terminal
public sealed record InstallOptions(string? Tools, bool DryRun, bool Backup);

// writes the workflow into the user's home and records what it owns, never overwriting a file the user changed
public sealed class InstallCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(InstallOptions options, CancellationToken ct)
    {
        var tools = ToolSelection.FromOptionOrPrompt(options.Tools, run.Env);
        var output = run.Env.Out;
        var templates = new WorkflowTemplates(new AssetStore());
        var plan = GlobalPlan.For(tools, run.Paths.Home, templates);
        var store = new StateStore(run.Paths.StatePath);
        var state = store.Load();

        var mode = new ApplyMode(options.DryRun, options.Backup, OnlyMissing: false);
        var changes = new PlanApplier(output, run.Env.Clock).Apply(plan, state, mode, trustedRoot: run.Paths.Home);
        RetireStaleSkills(tools, plan, state, options.DryRun);
        if (!options.DryRun)
        {
            store.Save(state);
        }

        if (tools.HasFlag(Tool.Cursor))
        {
            output.WriteLine("Cursor has no portable global skills directory. Run 'orchestrate cursor-rules --print' or 'orchestrate init-project --tools cursor --apply'.");
        }

        // kept from previous implementation: the summary ends with a space after the full stop
        output.WriteLine($"Install complete: {changes} file change(s){(options.DryRun ? " planned" : "")}. ");
        return Task.FromResult(ExitCode.Success);
    }

    // a skill the bundle no longer ships is removed if it is still the unchanged file we wrote
    void RetireStaleSkills(Tool tools, IReadOnlyList<PlannedFile> plan, StateDocument state, bool dryRun)
    {
        var output = run.Env.Out;
        var expected = plan.Select(file => Path.GetFullPath(file.Destination)).ToHashSet(PathRules.Comparer);
        foreach (var root in run.Paths.SkillRoots(tools))
        {
            foreach (var path in state.Files.Keys.Where(key => PathRules.IsUnder(key, root) && !expected.Contains(key)).ToArray())
            {
                if (FileSafety.TryExistingFile(path, out var issue) && issue is null && FileHash.OfFile(path) == state.Files[path])
                {
                    output.WriteLine($"REMOVE stale CLI-owned skill file {path}");
                    if (!dryRun)
                    {
                        File.Delete(path);
                    }
                }
                else
                {
                    output.WriteLine($"PRESERVE stale skill file {path}: changed, missing, or unsafe.");
                }
                state.Files.Remove(path);
            }
        }
    }
}
