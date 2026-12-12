using Orchestrate.Shared;

namespace Orchestrate.Features.Models;

// the tools and roles models.conf assigns a model to
static class ModelRoles
{
    public static readonly string[] Roles = ["orchestrator", "reviewer", "worker", "explorer", "verifier"];

    public static readonly string[] Tools = ["codex", "claude"];

    public static string Key(string tool, string role) => $"{tool}_{role}_MODEL".ToUpperInvariant();

    public static string Value(string? value) => value ?? "unavailable";

    public static void ValidateTool(string? tool)
    {
        if (tool is not null && tool is not ("codex" or "claude"))
        {
            throw OrchestrateException.Usage("--tool must be codex or claude.");
        }
    }
}
