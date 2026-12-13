using Orchestrate.Shared;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Features.Models;

public sealed record ModelsCandidateOptions(string? Config, string? Tool, string? Results);

// checks a proposed models.conf against the bundled one and the agent templates. changes nothing and adopts nothing
public sealed class ModelsCandidateCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(ModelsCandidateOptions options, CancellationToken ct)
    {
        ModelRoles.ValidateTool(options.Tool);
        var assets = new AssetStore();
        var baseline = ModelAssignments.Parse(assets.ReadText("models.conf"), assets);
        if (options.Config is null)
        {
            throw OrchestrateException.Usage("models candidate requires --config PATH.");
        }

        var candidate = ModelAssignments.Parse(File.ReadAllText(options.Config), assets);
        var output = run.Env.Out;
        output.WriteLine($"Candidate source: {Path.GetFullPath(options.Config)}; no files changed, no adoption performed.");
        foreach (var target in options.Tool is null ? ModelRoles.Tools : new[] { options.Tool })
        {
            foreach (var role in ModelRoles.Roles)
            {
                var key = ModelRoles.Key(target, role);
                var rendered = AgentTemplate.Render(target, role, candidate, assets);
                output.WriteLine($"{target}/{role}: {(baseline[key] == candidate[key] ? "unchanged" : "CHANGED")} configured {baseline[key]} -> {candidate[key]}; rendered {ModelRoles.Value(rendered.Model)}; effort {ModelRoles.Value(rendered.Effort)}.");
            }
        }

        output.WriteLine("Compatibility: static template substitution passed; runtime availability, supported effort, quality, latency, and cost are unverified. Static compatibility does not prove runtime compatibility.");
        EvaluationReport.Print(options.Results, output);
        return Task.FromResult(ExitCode.Success);
    }
}
