namespace Orchestrate.Parity;

public static class AllScenarios
{
    public static IReadOnlyList<Scenario> Get()
    {
        return
        [
            .. CliScenarios.Get(),
            .. EnvScenarios.Get(),
            .. Utf8Scenarios.Get(),
            .. InstallScenarios.Get(),
            .. MergeScenarios.Get(),
            .. SafetyScenarios.Get(),
            .. UninstallScenarios.Get(),
            .. ProjectScenarios.Get(),
            .. ModelScenarios.Get(),
            .. HeartbeatScenarios.Get(),
            .. HeartbeatUsageScenarios.Get(),
            .. HeartbeatClaudeScenarios.Get(),
            .. MutantKillScenarios.Get()
        ];
    }
}
