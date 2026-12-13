using System.Diagnostics;

namespace Orchestrate.Features.Update;

// swaps the running executable for a downloaded one
public static class SelfReplacer
{
    public static void Replace(string candidate, string self)
    {
        if (OperatingSystem.IsWindows())
        {
            // a running exe can be renamed but not overwritten, so a detached shell moves the staged copy once we have exited
            var staged = self + ".new.exe";
            File.Copy(candidate, staged, true);
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 2 > nul & move /y \"{staged}\" \"{self}\" > nul") { CreateNoWindow = true, UseShellExecute = false });
            return;
        }

        var stagedUnix = self + ".new";
        File.Copy(candidate, stagedUnix, true);
        File.Move(stagedUnix, self, true);
    }
}
