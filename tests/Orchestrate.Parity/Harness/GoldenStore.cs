using System.Text;

namespace Orchestrate.Parity;

public static class GoldenStore
{
    public const string RECORD_ENV = "ORCHESTRA_PARITY_RECORD";

    static readonly Lazy<string> Root = new(FindGoldenRoot);

    public static bool RecordMode => Environment.GetEnvironmentVariable(RECORD_ENV) == "1";

    public static string Directory => Root.Value;

    public static string PathFor(string scenarioId)
    {
        return System.IO.Path.Combine(Root.Value, scenarioId.Replace('/', System.IO.Path.DirectorySeparatorChar) + ".txt");
    }

    public static void Write(string scenarioId, string text)
    {
        var path = PathFor(scenarioId);
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.Replace("\r\n", "\n", StringComparison.Ordinal), new UTF8Encoding(false));
    }

    public static string? Read(string scenarioId)
    {
        var path = PathFor(scenarioId);
        return File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal) : null;
    }

    public static IReadOnlyList<string> AllIds()
    {
        return System.IO.Directory.EnumerateFiles(Root.Value, "*.txt", SearchOption.AllDirectories)
            .Select(file => System.IO.Path.GetRelativePath(Root.Value, file).Replace('\\', '/'))
            .Select(rel => rel[..^".txt".Length])
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    static string FindGoldenRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(dir.FullName, "Orchestrate.Parity.csproj")))
            {
                return System.IO.Path.Combine(dir.FullName, "Goldens");
            }
        }
        throw new InvalidOperationException("Could not find Orchestrate.Parity.csproj above " + AppContext.BaseDirectory);
    }
}
