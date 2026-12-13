using Orchestrate.Shared.Assets;
using static Orchestrate.Tests.WorkflowAssertions;

namespace Orchestrate.Tests;

// the policy and skills inside the exe, before any install copies them
public class BundledAssetsTests
{
    [Test]
    public async Task Shared_policy_requires_branch_verification_before_edits()
    {
        var policy = WorkflowPolicy();

        await Check.That(policy.Contains("clean working tree", StringComparison.Ordinal) && policy.Contains("attached HEAD", StringComparison.Ordinal) && policy.Contains("wait for confirmation", StringComparison.Ordinal) && policy.Contains("before editing", StringComparison.Ordinal), "shared policy requires branch verification before edits");
    }

    [Test]
    public async Task Shared_policy_routes_every_workflow_and_keeps_return_routes()
    {
        var policy = WorkflowPolicy();

        await Check.That(policy.Contains("agentic-feature-delivery", StringComparison.Ordinal) && policy.Contains("agentic-debugging", StringComparison.Ordinal) && policy.Contains("refactor-code", StringComparison.Ordinal) && policy.Contains("grill-me", StringComparison.Ordinal) && policy.Contains("bootstrap-agent-harness", StringComparison.Ordinal), "shared policy routes all primary and supporting workflows");
        await Check.That(policy.Contains("return to the primary workflow", StringComparison.Ordinal) && policy.Contains("read-only", StringComparison.Ordinal), "shared policy preserves return routes and audit scope");
    }

    [Test]
    public async Task Shared_policy_makes_model_reviews_opt_in_and_keeps_context_guardrails()
    {
        var flattened = Flatten(WorkflowPolicy());

        await Check.That(flattened.Contains("Run a read-only refactor audit or an independent model correctness review only when the user explicitly requests it for this task or a standing project rule opts in", StringComparison.Ordinal), "shared policy makes both model reviews opt-in");
        await Check.That(flattened.Contains("Keep deterministic checks, risk-based acceptance criteria, and the parent's own final diff inspection regardless of review opt-in", StringComparison.Ordinal), "shared policy preserves checks and parent inspection");
        await Check.That(flattened.Contains("When context grows or work changes phases", StringComparison.Ordinal)
            && flattened.Contains("Do not impose a fixed tool-turn ceiling", StringComparison.Ordinal)
            && flattened.Contains("handoff saves total tokens or latency", StringComparison.Ordinal), "shared policy covers efficient context, guardrails, and delegation");
    }

    [Test]
    public async Task Source_skills_route_reviews_by_opt_in()
    {
        var assets = new AssetStore();

        await FeatureRouting(assets.ReadText("skills/agentic-feature-delivery/SKILL.md"), "source feature skill");
        await DebugReviewRouting(assets.ReadText("skills/agentic-debugging/SKILL.md"), "source debugging skill");
    }

    [Test]
    public async Task Every_skill_name_is_found_from_its_skill_file()
    {
        var names = new AssetStore().SkillNames;

        await Assert.That(names).Contains("agentic-feature-delivery");
        await Assert.That(names).Contains("prep");
    }
}
