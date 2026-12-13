using Orchestrate.Cli;
using Orchestrate.Shared;

namespace Orchestrate.Tests;

// where the home and state folders come from, in the order the previous release looked
public class PathsTests
{
    static CliEnvironment Env(params (string Name, string Value)[] variables)
    {
        var map = variables.ToDictionary(v => v.Name, v => v.Value);
        return TestEnv.Create("/work") with
        {
            GetVariable = name => map.GetValueOrDefault(name),
            UserProfile = Path.Combine("profile", "me"),
            LocalAppData = Path.Combine("profile", "me", "local"),
        };
    }

    [Test]
    public async Task The_home_variable_wins_over_the_user_profile()
    {
        var paths = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "custom-home")));

        await Assert.That(paths.Home).IsEqualTo("custom-home");
    }

    [Test]
    public async Task Without_variables_home_is_the_user_profile()
    {
        await Assert.That(HarnessPaths.From(Env()).Home).IsEqualTo(Path.Combine("profile", "me"));
    }

    [Test]
    public async Task The_state_home_variable_is_used_as_given()
    {
        var paths = HarnessPaths.From(Env(("AGENT_HARNESS_STATE_HOME", "custom-state"), ("XDG_STATE_HOME", "xdg")));

        await Check.That(paths.StatePath == Path.Combine("custom-state", "state.json"), "legacy state-home override remains supported");
    }

    [Test]
    public async Task Windows_state_lives_under_local_app_data()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip.Test("windows only");
        }

        var paths = HarnessPaths.From(Env(("XDG_STATE_HOME", "xdg")));

        await Assert.That(paths.StatePath).IsEqualTo(Path.Combine("profile", "me", "local", "agent-harness", "state.json"));
    }

    [Test]
    public async Task Elsewhere_state_follows_xdg_then_the_home_default()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip.Test("not windows");
        }

        var xdg = HarnessPaths.From(Env(("XDG_STATE_HOME", "xdg"))).StatePath;
        var fallback = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h"))).StatePath;

        await Check.That(xdg == Path.Combine("xdg", "agent-harness", "state.json"), "legacy default state identity remains supported");
        await Assert.That(fallback).IsEqualTo(Path.Combine("h", ".local", "state", "agent-harness", "state.json"));
    }

    [Test]
    public async Task An_empty_home_variable_counts_as_unset()
    {
        await Assert.That(HarnessPaths.From(Env(("AGENT_HARNESS_HOME", ""))).Home).IsEqualTo(Path.Combine("profile", "me"));
    }

    [Test]
    [Arguments(" ")]
    [Arguments("   ")]
    [Arguments("\t")]
    public async Task A_whitespace_only_home_or_state_variable_counts_as_unset(string blank)
    {
        var unset = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h")));
        var home = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", blank)));
        var state = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h"), ("AGENT_HARNESS_STATE_HOME", blank)));

        await Assert.That(home.Home).IsEqualTo(Path.Combine("profile", "me"));
        await Assert.That(state.StatePath).IsEqualTo(unset.StatePath);
    }

    [Test]
    public async Task A_whitespace_only_xdg_variable_counts_as_unset()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip.Test("not windows");
        }

        var paths = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h"), ("XDG_STATE_HOME", "  ")));

        await Assert.That(paths.StatePath).IsEqualTo(Path.Combine("h", ".local", "state", "agent-harness", "state.json"));
    }

    [Test]
    public async Task An_empty_state_home_variable_counts_as_unset()
    {
        var unset = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h"))).StatePath;

        var empty = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h"), ("AGENT_HARNESS_STATE_HOME", ""))).StatePath;

        await Assert.That(empty).IsEqualTo(unset);
        await Assert.That(empty).IsNotEqualTo("state.json");
    }

    [Test]
    public async Task An_empty_xdg_variable_counts_as_unset()
    {
        if (OperatingSystem.IsWindows())
        {
            Skip.Test("not windows");
        }

        var paths = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", "h"), ("XDG_STATE_HOME", "")));

        await Assert.That(paths.StatePath).IsEqualTo(Path.Combine("h", ".local", "state", "agent-harness", "state.json"));
    }

    [Test]
    public async Task Empty_variables_still_yield_to_set_ones()
    {
        var paths = HarnessPaths.From(Env(("AGENT_HARNESS_HOME", ""), ("AGENT_HARNESS_STATE_HOME", "custom-state")));

        await Assert.That(paths.Home).IsEqualTo(Path.Combine("profile", "me"));
        await Assert.That(paths.StatePath).IsEqualTo(Path.Combine("custom-state", "state.json"));
    }

    [Test]
    public async Task Status_reports_the_state_file_from_the_override()
    {
        using var sandbox = Sandbox.Create();
        var compatible = Path.Combine(sandbox.Root, "compatible-state");

        var status = await InProcess.RunAsync(sandbox.Env(extra: new Dictionary<string, string> { ["AGENT_HARNESS_STATE_HOME"] = compatible }), "status");

        await Check.That(status.Stdout.Contains(Path.Combine(compatible, "state.json"), StringComparison.Ordinal), "legacy state-home override remains supported");
    }
}
