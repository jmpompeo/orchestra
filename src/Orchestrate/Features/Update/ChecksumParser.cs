using Orchestrate.Shared;

namespace Orchestrate.Features.Update;

// reads a SHA256SUMS file: one "<64 hex>  <file name>" per line
public static class ChecksumParser
{
    const int SHA256_HEX_LENGTH = 64;

    public static IReadOnlyDictionary<string, string> Parse(string manifest)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in manifest.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || parts[0].Length != SHA256_HEX_LENGTH || !parts[0].All(Uri.IsHexDigit))
            {
                throw OrchestrateException.Usage($"Invalid SHA-256 manifest entry: {line}");
            }

            var fileName = parts[1].TrimStart('*');
            if (!values.TryAdd(fileName, parts[0].ToLowerInvariant()))
            {
                throw OrchestrateException.Usage($"Duplicate SHA-256 manifest entry: {fileName}");
            }
        }
        return values;
    }
}
