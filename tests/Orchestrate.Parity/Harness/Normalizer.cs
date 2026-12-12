using System.Globalization;
using System.Text.RegularExpressions;

namespace Orchestrate.Parity;

// the only noise the harness hides. every rule is named; anything else must match byte for byte.
public sealed partial class Normalizer(Sandbox sandbox)
{
    public const string SANDBOX_PATHS = "SandboxPaths";
    public const string BACKUP_STAMP = "BackupStamp";
    public const string ISO_TIMESTAMP = "IsoTimestamp";
    public const string ELAPSED_SECONDS = "ElapsedSeconds";
    public const string LOOPBACK_PORT = "LoopbackPort";

    public static readonly IReadOnlyList<string> RuleNames = [SANDBOX_PATHS, BACKUP_STAMP, ISO_TIMESTAMP, ELAPSED_SECONDS, LOOPBACK_PORT];

    public string Apply(string text)
    {
        return LoopbackPort(ElapsedSeconds(IsoTimestamp(BackupStamp(SandboxPaths(text)))));
    }

    // the temp root and its subdirectories, in plain, json-escaped and forward-slash form, any case
    string SandboxPaths(string text)
    {
        (string Path, string Token)[] roots =
        [
            (sandbox.TmpDir, "<TMP>"),
            (sandbox.XdgDir, "<XDG>"),
            (sandbox.StateDir, "<STATE>"),
            (sandbox.ProjectDir, "<PROJECT>"),
            (sandbox.HomeDir, "<HOME>"),
            (sandbox.Abs("appdata"), "<APPDATA>"),
            (sandbox.Root, "<ROOT>")
        ];
        foreach (var (path, token) in roots)
        {
            text = text.Replace(path.Replace("\\", "\\\\", StringComparison.Ordinal), token, StringComparison.OrdinalIgnoreCase);
            text = text.Replace(path, token, StringComparison.OrdinalIgnoreCase);
            text = text.Replace(path.Replace('\\', '/'), token, StringComparison.OrdinalIgnoreCase);
        }
        return text;
    }

    // backups are named yyyyMMddHHmmss
    static string BackupStamp(string text)
    {
        return BackupStampPattern().Replace(text, ".backup.<STAMP>");
    }

    static string IsoTimestamp(string text)
    {
        return IsoPattern().Replace(text, "<TIMESTAMP>");
    }

    static string ElapsedSeconds(string text)
    {
        return ElapsedPattern().Replace(text, "\"elapsedSeconds\":<ELAPSED>");
    }

    string LoopbackPort(string text)
    {
        var port = sandbox.Port.ToString(CultureInfo.InvariantCulture);
        return Regex.Replace(text, "(?<![0-9])" + port + "(?![0-9])", "<PORT>");
    }

    [GeneratedRegex(@"\.backup\.\d{14}")]
    private static partial Regex BackupStampPattern();

    [GeneratedRegex(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})")]
    private static partial Regex IsoPattern();

    [GeneratedRegex("\"elapsedSeconds\":\\d+")]
    private static partial Regex ElapsedPattern();
}
