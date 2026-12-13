using System.Diagnostics;
using Orchestrate.E2E.Harness;

namespace Orchestrate.E2E.Cli;

// the previous release died on the first ctrl+c, scripts and agents rely on that to stop a stuck stdin reader
public class CtrlCTests
{
    static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(2);
    static readonly TimeSpan DeathTimeout = TimeSpan.FromSeconds(10);

    [Test]
    [SkipOnWindows]
    public async Task The_first_sigint_ends_a_command_blocked_on_stdin()
    {
        using var sandbox = E2eSandbox.Create();
        var runDir = Path.Combine(sandbox.Root, "run");
        var init = await sandbox.RunAsync("heartbeat", "init", "--dir", runDir, "--run-id", "ctrlc", "--total-tasks", "1", "--time-budget-minutes", "10", "--stale-after-seconds", "30");
        await Assert.That(init.ExitCode).IsEqualTo(0);

        using var process = Process.Start(OrchestrateProcess.StartInfo(["heartbeat", "collect-codex", "--dir", runDir], sandbox.Options))!;
        await Task.Delay(StartupWait);
        using (var kill = Process.Start("kill", ["-INT", process.Id.ToString()])!)
        {
            await kill.WaitForExitAsync();
        }

        using var cts = new CancellationTokenSource(DeathTimeout);
        try
        {
            await process.WaitForExitAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("the process survived the first SIGINT");
        }

        await Assert.That(process.HasExited).IsTrue();
    }

    public sealed class SkipOnWindowsAttribute : SkipAttribute
    {
        public SkipOnWindowsAttribute() : base("sends SIGINT, which windows cannot") { }

        public override Task<bool> ShouldSkip(TestRegisteredContext context) => Task.FromResult(OperatingSystem.IsWindows());
    }
}
