using Orchestrate.Shared;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Features.Models;

public sealed record ModelsInspectOptions(string? Tool, string? Evidence);

// compares the bundled model assignments with the installed agent files and any evidence the user supplies. read-only
public sealed class ModelsInspectCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(ModelsInspectOptions options, CancellationToken ct)
    {
        ModelRoles.ValidateTool(options.Tool);
        if (options.Tool is null)
        {
            throw OrchestrateException.Usage("models inspect requires --tool codex|claude.");
        }

        var assets = new AssetStore();
        var baseline = ModelAssignments.Parse(assets.ReadText("models.conf"), assets);
        var reports = ModelEvidence.Read(options.Evidence);
        var output = run.Env.Out;
        output.WriteLine("Assignments source: bundled models.conf (rerun installer after assignment changes).\nInstalled definitions do not prove runtime selection. Native token totals are not model evidence.");
        foreach (var role in ModelRoles.Roles)
        {
            InspectRole(options.Tool, role, baseline, reports, assets);
        }
        return Task.FromResult(ExitCode.Success);
    }

    void InspectRole(string tool, string role, Dictionary<string, string> config, List<Observation> reports, AssetStore assets)
    {
        var output = run.Env.Out;
        var expected = AgentTemplate.Render(tool, role, config, assets);
        output.WriteLine($"{tool}/{role}: configured={config[ModelRoles.Key(tool, role)]}; configured effort=unavailable (fixed by template); rendered={ModelRoles.Value(expected.Model)}; rendered effort={ModelRoles.Value(expected.Effort)}");
        if (role == "orchestrator")
        {
            output.WriteLine("  advisory only: primary model is selected in tool UI/config; installed definition unavailable.");
        }
        else
        {
            PrintInstalled(tool, expected);
        }

        foreach (var stage in ModelEvidence.Stages)
        {
            var matches = reports.Where(o => o.Tool == tool && o.Role == role && o.Stage == stage).ToArray();
            if (matches.Length == 0)
            {
                output.WriteLine($"  {stage}=unavailable; effort=unavailable");
            }

            foreach (var report in matches)
            {
                output.WriteLine($"  {report.Stage}={report.Model}; effort={report.Effort}; session={report.SessionId}; role={report.Role}; source={report.Source}; reported/unverified (supplied file, authenticity not verified)");
            }
        }
    }

    void PrintInstalled(string tool, RenderedAgent expected)
    {
        var output = run.Env.Out;
        var path = Path.Combine(run.Paths.Home, "." + tool, "agents", expected.FileName!);
        if (!File.Exists(path))
        {
            output.WriteLine($"  installed=missing; installed effort=unavailable; path={path}");
            return;
        }

        var text = File.ReadAllText(path);
        var actual = AgentTemplate.ReadFields(text, tool);
        var drift = text == expected.Text ? "matched" : "full-file modified";
        var assignment = actual.Model != expected.Model || actual.Effort != expected.Effort ? "stale/overridden assignment" : "matched";
        output.WriteLine($"  installed={ModelRoles.Value(actual.Model)}; installed effort={ModelRoles.Value(actual.Effort)}; drift={drift}; assignment={assignment}; path={path}");
    }
}
