namespace Orchestrate.Cli.Arguments;

// every command a user can type, and the nearest one to a mistyped name
public static class CommandNames
{
    const int MAX_SUGGESTION_DISTANCE = 2;

    public static readonly string[] Config = ["install", "uninstall", "status", "doctor", "init-project", "cursor-rules", "update", "skill"];

    public const string MODELS = "models";
    public const string HEARTBEAT = "heartbeat";
    public const string HELP = "help";

    static readonly string[] All = [.. Config, MODELS, HEARTBEAT, HELP];

    // null when nothing is close enough. on a tie the command listed first wins
    public static string? Closest(string typed)
    {
        var lowered = typed.ToLowerInvariant();
        string? best = null;
        var bestDistance = MAX_SUGGESTION_DISTANCE + 1;
        foreach (var name in All)
        {
            var distance = EditDistance(lowered, name);
            if (distance < bestDistance)
            {
                best = name;
                bestDistance = distance;
            }
        }
        return best;
    }

    static int EditDistance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var substitution = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(substitution, Math.Min(previous[j], current[j - 1]) + 1);
            }
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
    }
}
