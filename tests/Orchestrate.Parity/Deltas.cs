using System.Collections.Concurrent;

namespace Orchestrate.Parity;

// stage 4 fills this in. each entry is one approved behavior change with a matcher that accepts only that change.
// empty on purpose while the suite pins the legacy exe.
public static class Deltas
{
    public static readonly IReadOnlyList<Delta> All = [];
}

public static class DeltaLedger
{
    static readonly ConcurrentDictionary<string, int> Counts = new(StringComparer.Ordinal);

    public static void Record(IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            Counts.AddOrUpdate(id, 1, (_, count) => count + 1);
        }
    }

    public static IReadOnlyCollection<string> Fired => Counts.Keys.ToArray();
}
