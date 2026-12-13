using Orchestrate.Shared.Assets;

namespace Orchestrate.Tests;

// the wording checks the bundled policy and skills must keep passing, whichever file they were installed into
static class WorkflowAssertions
{
    public static string Flatten(string value) => string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string WorkflowPolicy() => new AssetStore().ReadText("global/shared/workflow-policy.md").Trim();

    public static async Task RenderedPolicy(string output, string policy, string destination)
    {
        await Check.That(output.Contains(policy, StringComparison.Ordinal), $"{destination} contains the complete shared workflow policy");
        await Check.That(!output.Contains("{{WORKFLOW_POLICY}}", StringComparison.Ordinal), $"{destination} has no unresolved workflow marker");
    }

    public static async Task FeatureRouting(string output, string destination)
    {
        var text = Flatten(output);
        await Check.That(text.Contains("localized, low-risk feature work directly without subagents", StringComparison.Ordinal)
            && text.Contains("Model reviews are opt-in at every risk tier", StringComparison.Ordinal),
            $"{destination} routes localized low-risk features directly");
        await Check.That(text.Contains("Only when the user explicitly requests a refactor audit for this task or a standing project rule opts in", StringComparison.Ordinal)
            && text.Contains("reviewable draft or diff", StringComparison.Ordinal),
            $"{destination} requires opt-in before a refactor audit");
        await Check.That(text.Contains("Only when the user explicitly requests an independent correctness review for this task or a standing project rule opts in", StringComparison.Ordinal)
            && text.Contains("A refactor audit does not opt in to a correctness review, or vice versa", StringComparison.Ordinal),
            $"{destination} requires separate opt-in for a correctness review");
        await Check.That(!text.Contains("For module-level, cross-cutting, or high-consequence feature work, obtain", StringComparison.Ordinal),
            $"{destination} has no mandatory correctness review by risk tier");
    }

    public static async Task DebugReviewRouting(string output, string destination)
    {
        var text = Flatten(output);
        await Check.That(text.Contains("correctness review only when the user explicitly requests it for this task or a standing project rule opts in", StringComparison.Ordinal),
            $"{destination} requires opt-in for a correctness review");
        await Check.That(!text.Contains("For non-trivial fixes, obtain an independent read-only review", StringComparison.Ordinal),
            $"{destination} has no mandatory correctness review for non-trivial fixes");
    }
}
