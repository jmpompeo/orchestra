namespace Orchestrate.Shared.Files;

// only windows compares paths case-insensitively; macos and linux compare ordinally (kept from previous implementation)
public static class PathRules
{
    public static StringComparer Comparer => OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public static bool IsUnder(string path, string root) =>
        path.StartsWith(
            Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
