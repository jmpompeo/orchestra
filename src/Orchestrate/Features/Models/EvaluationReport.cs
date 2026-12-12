using System.Text.Json;
using Orchestrate.Shared;

namespace Orchestrate.Features.Models;

// prints an evaluate-efficiency v1 report next to a candidate. supplied reports are never trusted as identity evidence
static class EvaluationReport
{
    const string SYNTHETIC = "synthetic-fixture-only";
    const string RECORDED = "recorded-trials";

    public static void Print(string? path, TextWriter output)
    {
        if (path is null)
        {
            output.WriteLine("Experiment results: unavailable; runtime-reported actual model and effort unavailable.");
            return;
        }

        using var document = JsonFiles.Parse(path);
        var root = document.RootElement;
        var version = Required(root, "version", JsonValueKind.Number);
        if (!version.TryGetInt32(out var number) || number != 1)
        {
            throw OrchestrateException.Usage("Evaluation report version must be 1.");
        }

        var evidence = Required(root, "evidence", JsonValueKind.String).GetString();
        if (evidence is not (SYNTHETIC or RECORDED))
        {
            throw OrchestrateException.Usage("Unknown evaluation report evidence kind.");
        }

        var combined = Required(root, "combined", JsonValueKind.Object);
        var batches = Required(root, "batches", JsonValueKind.Object);
        var heldOut = Required(root, "heldOut", JsonValueKind.Object);
        var pooled = Required(root, "pooled", JsonValueKind.Object);
        _ = Required(root, "unmatched", JsonValueKind.Array);

        // validate every comparison before printing any supplied result
        foreach (var comparison in new[] { combined, heldOut, pooled }.Concat(batches.EnumerateObject().Select(property => property.Value)))
        {
            Validate(comparison);
        }

        output.WriteLine($"Evaluation report: {Path.GetFullPath(path)}; evidence={evidence}; reported/unverified (supplied file, authenticity not verified).");
        if (evidence == SYNTHETIC)
        {
            output.WriteLine("Synthetic fixture only: no productivity or runtime compatibility claim.");
        }

        output.WriteLine("Recorded evaluation results are separate from static config compatibility and do not establish runtime model identity or readiness to adopt. Adoption requires explicit user approval.");
        PrintComparison("pooled (descriptive)", pooled, output);
        PrintComparison("combined batch", combined, output);
        foreach (var batch in batches.EnumerateObject())
        {
            PrintComparison("batch " + batch.Name, batch.Value, output);
        }
        PrintComparison("heldOut", heldOut, output);
    }

    static void Validate(JsonElement comparison)
    {
        var matched = Required(comparison, "matchedTasks", JsonValueKind.Number);
        if (!matched.TryGetInt32(out var count) || count < 0)
        {
            throw OrchestrateException.Usage("Invalid evaluation matchedTasks.");
        }

        var variants = Required(comparison, "variants", JsonValueKind.Object);
        foreach (var variant in new[] { "baseline", "candidate" })
        {
            var values = Required(variants, variant, JsonValueKind.Object);
            foreach (var key in new[] { "attempts", "failed", "retried", "acceptedTasks", "deterministicPassedTasks" })
            {
                if (!Required(values, key, JsonValueKind.Number).TryGetInt32(out var countValue) || countValue < 0)
                {
                    throw OrchestrateException.Usage($"Invalid evaluation {key}.");
                }
            }
        }

        _ = Required(comparison, "metrics", JsonValueKind.Object);
        _ = Required(comparison, "targets", JsonValueKind.Object);
    }

    static JsonElement Required(JsonElement value, string name, JsonValueKind kind)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty(name, out var field) || field.ValueKind != kind)
        {
            throw OrchestrateException.Usage($"Invalid evaluation report: requires {name} ({kind}).");
        }
        return field;
    }

    static void PrintComparison(string label, JsonElement comparison, TextWriter output)
    {
        output.WriteLine($"  {label}: matchedTasks={comparison.GetProperty("matchedTasks")}; variants={comparison.GetProperty("variants").GetRawText()}");
        output.WriteLine($"  {label} metrics (reported): {comparison.GetProperty("metrics").GetRawText()}");
        output.WriteLine($"  {label} targets (reported/unverified): {comparison.GetProperty("targets").GetRawText()}");
    }
}
