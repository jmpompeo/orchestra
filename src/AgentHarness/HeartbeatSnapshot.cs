using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentHarness;

// A full report is replaced atomically. Hook/usage/task writes never restamp its evidence.
public sealed class HeartbeatSnapshot
{
    public required string Outcome { get; set; }
    public required string Phase { get; set; }
    public required string Current { get; set; }
    public required string Next { get; set; }
    public required string[] Changes { get; set; }
    public required SnapshotTask[] Tasks { get; set; }
    public required SnapshotAction? Action { get; set; }
    public required string Implementation { get; set; }
    public required string Validation { get; set; }
    public required string OutcomeStatus { get; set; }
    public required string OutcomeEvidence { get; set; }
    public string Source { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }

    internal static bool Text(string? value, int max = 4096, bool empty = false) =>
        value is not null && value.Length <= max && (empty || !string.IsNullOrWhiteSpace(value));

    internal static bool Valid(HeartbeatSnapshot report, bool recorded) =>
        Text(report.Outcome) && Text(report.Current) && Text(report.Next) &&
        report.Phase is "pending" or "progressing" or "validating" or "retrying" or "blocked" or "awaiting-input" or "resumed" or "completed" &&
        report.Changes is { Length: <= 30 } && report.Changes.All(x => Text(x)) &&
        report.Tasks is { Length: > 0 and <= 200 } && report.Tasks.All(x => x is not null &&
            HeartbeatStore.ValidRunId(x.Id) && Text(x.Name, 256) &&
            x.State is "pending" or "in-progress" or "implemented" or "verified" &&
            Text(x.Evidence, empty: x.State == "pending")) &&
        report.Tasks.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() == report.Tasks.Length &&
        (report.Action is null || Text(report.Action.Needed) && Text(report.Action.Blocks)) &&
        (report.Phase is not ("blocked" or "awaiting-input") || report.Action is not null) &&
        report.Implementation is "pending" or "in-progress" or "complete" &&
        report.Validation is "pending" or "in-progress" or "passed" or "failed" &&
        report.OutcomeStatus is "unverified" or "achieved" or "not-achieved" &&
        Text(report.OutcomeEvidence, empty: report.OutcomeStatus == "unverified") &&
        (report.Phase != "completed" || report.Implementation == "complete" && report.Validation == "passed" && report.Action is null && report.Tasks.All(x => x.State == "verified")) &&
        (!recorded || Text(report.Source, 256) && report.UpdatedAt != default);
}

public sealed class SnapshotTask
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string State { get; set; }
    public required string Evidence { get; set; }
}

public sealed class SnapshotAction
{
    public required string Needed { get; set; }
    public required string Blocks { get; set; }
}

public static partial class Heartbeat
{
    private static int Report(string file, IReadOnlyDictionary<string, string> options)
    {
        var source = Require(options, "source");
        if (!HeartbeatSnapshot.Text(source, 256) || source.Any(char.IsControl))
            throw new ArgumentException("--source must name the report evidence (at most 256 characters, no controls).");
        var input = Require(options, "file");
        if (new FileInfo(input).Length > 1_000_000) throw new ArgumentException("Snapshot input exceeds 1 MB.");
        HeartbeatSnapshot report;
        try
        {
            var json = File.ReadAllText(input);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                document.RootElement.TryGetProperty("updatedAt", out _) || document.RootElement.TryGetProperty("source", out _))
                throw new ArgumentException("Report source and updatedAt are assigned by the writer; omit them from input.");
            report = JsonSerializer.Deserialize<HeartbeatSnapshot>(json, new JsonSerializerOptions(HeartbeatStore.JsonOptions)
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
                PropertyNameCaseInsensitive = false
            }) ?? throw new ArgumentException("Snapshot must be an object.");
        }
        catch (JsonException ex) { throw new ArgumentException("Invalid snapshot JSON: " + ex.Message); }
        if (!HeartbeatSnapshot.Valid(report, recorded: false))
            throw new ArgumentException("Invalid snapshot fields: supply purpose, phase, current/next, changes, named tasks with evidence, delivery/outcome states, and action for blocked or awaiting-input. Completed requires verified tasks, complete implementation and passed validation.");
        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        report.Source = source;
        report.UpdatedAt = DateTimeOffset.UtcNow;
        state.Snapshot = report;
        HeartbeatStore.Write(file, state, overwrite: true);
        return 0;
    }

    private static string DashboardPath(string file) => Path.Combine(Path.GetDirectoryName(file)!, "dashboard.html");
    private static string HashDashboard(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));

    private static void CheckDashboard(string file, HeartbeatState state)
    {
        var path = DashboardPath(file);
        HeartbeatStore.RefuseLinkedFile(path);
        if (Directory.Exists(path)) throw new InvalidOperationException("A directory blocks dashboard.html.");
        if (File.Exists(path) && (state.DashboardHash is null || HashDashboard(path) != state.DashboardHash))
            throw new InvalidOperationException("Preserving modified or unowned dashboard.html; move it aside explicitly before generating the canonical dashboard.");
    }

    private static void WriteDashboard(string file, HeartbeatState state)
    {
        var path = DashboardPath(file);
        var temporary = Path.Combine(Path.GetDirectoryName(file)!, $".dashboard.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var input = typeof(Heartbeat).Assembly.GetManifestResourceStream("AgentHarness.Dashboard.html")
                ?? throw new InvalidOperationException("Bundled dashboard asset unavailable."))
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                input.CopyTo(output);
            CheckDashboard(file, state);
            File.Move(temporary, path, overwrite: true);
            state.DashboardHash = HashDashboard(path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static int Dashboard(string file)
    {
        using var guard = HeartbeatStore.Lock(file);
        var state = HeartbeatStore.Read(file);
        CheckDashboard(file, state);
        WriteDashboard(file, state);
        HeartbeatStore.Write(file, state, overwrite: true);
        Console.WriteLine(DashboardPath(file));
        return 0;
    }
}
