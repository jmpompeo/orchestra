using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

static class ReportVerb
{
    const long MAX_INPUT_BYTES = 1_000_000;
    const int MAX_SOURCE_LENGTH = 256;

    public static int Run(HeartbeatContext ctx, string file, HeartbeatArgs args)
    {
        var source = args.Require("source");
        if (!Validation.Text(source, MAX_SOURCE_LENGTH) || source.Any(char.IsControl))
        {
            throw new ArgumentException("--source must name the report evidence (at most 256 characters, no controls).");
        }

        var input = args.Require("file");
        if (new FileInfo(input).Length > MAX_INPUT_BYTES)
        {
            throw new ArgumentException("Snapshot input exceeds 1 MB.");
        }

        HeartbeatSnapshot report;
        try
        {
            var json = File.ReadAllText(input);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                document.RootElement.TryGetProperty("updatedAt", out _) || document.RootElement.TryGetProperty("source", out _))
            {
                throw new ArgumentException("Report source and updatedAt are assigned by the writer; omit them from input.");
            }

            report = JsonSerializer.Deserialize(json, SnapshotInputJson.Default.HeartbeatSnapshot)
                ?? throw new ArgumentException("Snapshot must be an object.");
        }
        catch (JsonException ex) { throw new ArgumentException("Invalid snapshot JSON: " + LegacyJsonMessage.Restore(ex.Message)); }
        if (!Validation.ValidSnapshot(report, recorded: false))
        {
            throw new ArgumentException("Invalid snapshot fields: supply purpose, phase, current/next, changes, named tasks with evidence, delivery/outcome states, and action for blocked or awaiting-input. Completed requires verified tasks, complete implementation and passed validation.");
        }

        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        report.Source = source;
        report.UpdatedAt = ctx.Now;
        state.Snapshot = report;
        HeartbeatStore.Write(file, state, overwrite: true);
        return 0;
    }
}
