using System.Text.Json;
using Orchestrate.Shared;

namespace Orchestrate.Features.Models;

// one thing a user says a tool did: which model, at what stage, told by what source. never verified
sealed record Observation(string Tool, string SessionId, string Role, string Source, string Stage, string Model, string Effort);

static class ModelEvidence
{
    public static readonly string[] Stages = ["selected", "requested", "runtime-reported"];

    public static List<Observation> Read(string? path)
    {
        if (path is null)
        {
            return [];
        }

        using var document = JsonFiles.Parse(path);
        if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("observations", out var observations) || observations.ValueKind != JsonValueKind.Array)
        {
            throw OrchestrateException.Usage("Evidence/results must contain an observations array; token totals are not model evidence.");
        }

        var result = new List<Observation>();
        foreach (var item in observations.EnumerateArray())
        {
            var report = new Observation(
                Required(item, "tool"),
                Required(item, "sessionId"),
                Required(item, "role"),
                Required(item, "source"),
                Required(item, "stage"),
                Required(item, "model"),
                item.TryGetProperty("effort", out var effort) && effort.ValueKind != JsonValueKind.Null ? Required(item, "effort") : "unavailable");
            if (report.Tool is not ("codex" or "claude") || !ModelRoles.Roles.Contains(report.Role) || !Stages.Contains(report.Stage))
            {
                throw OrchestrateException.Usage("Observation tool, role, or stage is invalid.");
            }
            result.Add(report);
        }
        return result;
    }

    static string Required(JsonElement item, string name)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(name, out var field) || field.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(field.GetString()))
        {
            throw OrchestrateException.Usage($"Each observation requires explicit {name} identity/value.");
        }

        var value = field.GetString()!;
        if (value.Any(char.IsControl))
        {
            throw OrchestrateException.Usage($"Observation {name} contains control characters.");
        }
        return value;
    }
}
