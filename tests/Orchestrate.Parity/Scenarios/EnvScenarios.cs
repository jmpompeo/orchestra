namespace Orchestrate.Parity;

// variables that are set but empty. the old exe used the empty value as a path, relative to the working directory
public static class EnvScenarios
{
    static IReadOnlyDictionary<string, string> Empty(string name) => new Dictionary<string, string> { [name] = "" };

    public static IEnumerable<Scenario> Get()
    {
        // read-only commands only: the new exe falls back to the real user profile here, which no scenario may write to
        foreach (var command in new[] { "status", "doctor" })
        {
            yield return ScenarioBuilder.New("env/home-empty-" + command).Expect(Deltas.EMPTY_ENV).RunWithEnv(Empty("AGENT_HARNESS_HOME"), command);
            yield return ScenarioBuilder.New("env/state-home-empty-" + command).Expect(Deltas.EMPTY_ENV).RunWithEnv(Empty("AGENT_HARNESS_STATE_HOME"), command);
            // XDG_STATE_HOME is only read off windows, where the parity corpus runs
            yield return ScenarioBuilder.New("env/xdg-empty-" + command).RunWithEnv(Empty("XDG_STATE_HOME"), command);
        }
    }
}
