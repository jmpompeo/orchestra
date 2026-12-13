namespace Orchestrate.Parity;

// output that names a path with characters outside ascii. the old exe wrote redirected output in the console code page
public static class Utf8Scenarios
{
    // the characters the scenarios use, and what the old exe wrote for them on windows
    public const string NON_ASCII = "\u00e9\u65e5\u672c";
    public const string LEGACY_MANGLED = "\uFFFD??";

    const string DIR = "{project}/run-é日本";

    public static IEnumerable<Scenario> Get()
    {
        yield return ScenarioBuilder.New("utf8/heartbeat-init-prints-a-non-ascii-path").Expect(Deltas.UTF8_OUTPUT)
            .Run("heartbeat", "init", "--dir", DIR, "--run-id", "r1", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1");
        yield return ScenarioBuilder.New("utf8/heartbeat-status-after-init-in-a-non-ascii-dir").Expect(Deltas.UTF8_OUTPUT)
            .Run("heartbeat", "init", "--dir", DIR, "--run-id", "r1", "--total-tasks", "1", "--time-budget-minutes", "1", "--stale-after-seconds", "1")
            .Run("heartbeat", "status", "--dir", DIR);
        yield return ScenarioBuilder.New("utf8/error-names-a-non-ascii-path").Expect(Deltas.UTF8_OUTPUT)
            .Seed(sb => sb.Write("state/\u00e9\u65e5\u672c/state.json", "{"))
            .RunWithEnv(new Dictionary<string, string> { ["AGENT_HARNESS_STATE_HOME"] = "{state}/\u00e9\u65e5\u672c" }, "status");
        yield return ScenarioBuilder.New("utf8/doctor-with-a-non-ascii-home").Expect(Deltas.UTF8_OUTPUT)
            .RunWithEnv(new Dictionary<string, string> { ["AGENT_HARNESS_HOME"] = "{home}/é日本" }, "doctor");
        yield return ScenarioBuilder.New("utf8/ascii-output-is-unchanged").Run("doctor");
    }
}
