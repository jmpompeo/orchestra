using System.Diagnostics;
using System.Text;
using Orchestrate.Cli;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Ownership;
using Orchestrate.Shared.Plan;

namespace Orchestrate.Tests;

// paths the black-box parity corpus cannot pin deterministically: a fixed clock and links above the home folder
public class MutantKillTests
{
    sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Test]
    public async Task Two_backups_in_the_same_second_get_dot_one_then_dot_two()
    {
        using var temp = TempDir.Create();
        var destination = Path.Combine(temp.Path, "file.txt");
        var plan = new[] { new PlannedFile("src", destination, Encoding.UTF8.GetBytes("new\n")) };
        var state = StateDocument.Empty();
        var mode = new ApplyMode(DryRun: false, Backup: true, OnlyMissing: false);
        var applier = new PlanApplier(TextWriter.Null, new FixedClock(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)));
        var stamp = destination + ".backup.20260102030405";

        File.WriteAllText(destination, "mine 1\n");
        applier.Apply(plan, state, mode, temp.Path);
        File.WriteAllText(destination, "mine 2\n");
        applier.Apply(plan, state, mode, temp.Path);
        File.WriteAllText(destination, "mine 3\n");
        applier.Apply(plan, state, mode, temp.Path);

        await Check.That(File.ReadAllText(stamp) == "mine 1\n", "first backup has no suffix");
        await Check.That(File.ReadAllText(stamp + ".1") == "mine 2\n", "second backup in the same second gets .1");
        await Check.That(File.ReadAllText(stamp + ".2") == "mine 3\n", "third backup gets .2");
    }

    [Test]
    public async Task A_link_above_the_trusted_root_is_not_a_linked_parent()
    {
        using var temp = TempDir.Create();
        var real = Path.Combine(temp.Path, "real");
        Directory.CreateDirectory(Path.Combine(real, "home", ".claude"));
        var link = Path.Combine(temp.Path, "link");
        if (!TryLinkDirectory(link, real))
        {
            Skip.Test("could not create a directory link here");
        }

        try
        {
            var root = Path.Combine(link, "home");
            var file = Path.Combine(root, ".claude", "CLAUDE.md");

            await Check.That(!FileSafety.LinkedParent(file, root), "the walk stops at the trusted root, so a link above it is the user's own business");
            await Check.That(FileSafety.LinkedParent(file, temp.Path), "with the link inside the trusted root it is refused");
        }
        finally
        {
            Directory.Delete(link, recursive: false);
        }
    }

    [Test]
    public async Task A_cancelled_run_exits_aborted_with_one_error_line()
    {
        using var temp = TempDir.Create();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();
        var env = TestEnv.Create(temp.Path) with { Out = stdout, Error = stderr, ProcessPath = Path.Combine(temp.Path, "orchestrate.exe") };

        var exit = await new OrchestrateApp(env, cts.Token).RunAsync(["update"]);

        await Check.That((int)exit == 3, "cancellation is exit code 3, got " + (int)exit + " stderr: " + stderr);
        await Check.That(stderr.ToString() == "Error: cancelled" + Environment.NewLine, "cancellation prints one error line, got: " + stderr);
    }

    static bool TryLinkDirectory(string link, string target)
    {
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                Directory.CreateSymbolicLink(link, target);
                return true;
            }

            var info = new ProcessStartInfo("cmd.exe") { RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            info.ArgumentList.Add("/c");
            info.ArgumentList.Add("mklink");
            info.ArgumentList.Add("/J");
            info.ArgumentList.Add(link);
            info.ArgumentList.Add(target);
            using var process = Process.Start(info)!;
            process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
