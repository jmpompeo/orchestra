namespace Orchestrate.Shared.Ownership;

// which files the cli wrote, by path, with the hash it wrote. the property names are the file format
public sealed record StateDocument(int Version, Dictionary<string, string> Files)
{
    public static StateDocument Empty() => new(1, new Dictionary<string, string>(StringComparer.Ordinal));
}
