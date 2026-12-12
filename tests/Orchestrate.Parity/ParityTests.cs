namespace Orchestrate.Parity;

// the differential suite: every scenario against the exe in ORCHESTRA_PARITY_EXE, compared to its golden
public class ParityTests
{
    public static IEnumerable<Func<Scenario>> Scenarios()
    {
        // ORCHESTRA_PARITY_ONLY=substring[,substring] narrows a run to matching scenario ids
        var only = (Environment.GetEnvironmentVariable("ORCHESTRA_PARITY_ONLY") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var scenario in AllScenarios.Get().Where(s => only.Length == 0 || only.Any(f => s.Id.Contains(f, StringComparison.Ordinal))))
        {
            var captured = scenario;
            yield return () => captured;
        }
    }

    [Test]
    [MethodDataSource(nameof(Scenarios))]
    public async Task Scenario_matches_its_golden(Scenario scenario)
    {
        string actual;
        try
        {
            actual = await ScenarioRunner.RenderAsync(scenario);
        }
        catch (ScenarioSkipped skipped)
        {
            Skip.Test(skipped.Message);
            return;
        }
        if (GoldenStore.RecordMode)
        {
            GoldenStore.Write(scenario.Id, actual);
            return;
        }
        var golden = GoldenStore.Read(scenario.Id)
            ?? throw new InvalidOperationException($"No golden for {scenario.Id}. Record it from the oracle with {GoldenStore.RECORD_ENV}=1.");
        var verdict = new DeltaJudge(Deltas.All).Judge(scenario.Id, scenario.Deltas, golden, actual.Replace("\r\n", "\n", StringComparison.Ordinal));
        DeltaLedger.Record(verdict.Fired);
        if (!verdict.Passed)
        {
            throw new InvalidOperationException(verdict.Message);
        }
    }
}
