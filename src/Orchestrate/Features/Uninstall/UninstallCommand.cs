using Orchestrate.Shared;
using Orchestrate.Shared.Assets;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Managed;
using Orchestrate.Shared.Ownership;
using Orchestrate.Shared.Plan;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Features.Uninstall;

// tools is --tools as typed, uninstall never asks
public sealed record UninstallOptions(string? Tools, bool DryRun);

// removes only the files the cli wrote and the user has not touched, plus the managed block in shared instruction files
public sealed class UninstallCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(UninstallOptions options, CancellationToken ct)
    {
        var tools = options.Tools is null
            ? throw OrchestrateException.Usage("uninstall requires --tools codex,claude.")
            : ToolSelection.Parse(options.Tools);
        if (tools.HasFlag(Tool.Cursor))
        {
            throw OrchestrateException.Usage("Cursor has no global installation to uninstall. Project files are never removed automatically.");
        }

        var output = run.Env.Out;
        var store = new StateStore(run.Paths.StatePath);
        var state = store.Load();
        var trackedPaths = state.Files.Keys.ToHashSet(PathRules.Comparer);
        var plan = GlobalPlan.For(tools, run.Paths.Home, new WorkflowTemplates(new AssetStore()));
        var expected = plan.Select(file => file.Destination).ToHashSet(PathRules.Comparer);
        var roots = run.Paths.SkillRoots(tools);
        var candidates = state.Files.Keys.Where(path => expected.Contains(path) || roots.Any(root => PathRules.IsUnder(path, root))).ToArray();

        var removed = 0;
        foreach (var path in candidates)
        {
            removed += RemoveOwnedFile(path, state, options.DryRun);
        }

        foreach (var file in plan.Where(file => file.Mergeable && !trackedPaths.Contains(Path.GetFullPath(file.Destination))))
        {
            InstructionBlocks.Remove(file.Destination, run.Paths.Home, options.DryRun, output);
        }

        if (!options.DryRun)
        {
            store.Save(state);
        }

        output.WriteLine($"Uninstall complete: {removed} unchanged CLI-owned file(s) {(options.DryRun ? "would be " : "")}removed. Project files were not touched.");
        return Task.FromResult(ExitCode.Success);
    }

    // 1 when the file was (or would be) deleted. a file that vanished or changed is just forgotten
    int RemoveOwnedFile(string path, StateDocument state, bool dryRun)
    {
        var output = run.Env.Out;
        var recorded = state.Files[path];
        if (!FileSafety.TryExistingFile(path, out var issue))
        {
            state.Files.Remove(path);
            return 0;
        }

        if (issue is not null)
        {
            output.WriteLine($"PRESERVE {path}: {issue}");
            state.Files.Remove(path);
            return 0;
        }

        if (FileHash.OfFile(path) != recorded)
        {
            output.WriteLine($"PRESERVE {path}: changed since Orchestra installed it.");
            state.Files.Remove(path);
            return 0;
        }

        output.WriteLine($"REMOVE {path}");
        if (!dryRun)
        {
            File.Delete(path);
        }

        state.Files.Remove(path);
        return 1;
    }
}
