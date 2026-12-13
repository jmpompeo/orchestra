using System.Security.Cryptography;

namespace Orchestrate.Shared.Files;

// lowercase hex sha-256, the form the state file stores
public static class FileHash
{
    public static string Of(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static string OfFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
