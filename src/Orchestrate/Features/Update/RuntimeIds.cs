using System.Runtime.InteropServices;
using Orchestrate.Shared;

namespace Orchestrate.Features.Update;

// the release asset suffix for this machine
public static class RuntimeIds
{
    public static string Current()
    {
        var architecture = RuntimeInformation.ProcessArchitecture;
        if (OperatingSystem.IsMacOS() && architecture == Architecture.Arm64)
        {
            return "osx-arm64";
        }

        if (OperatingSystem.IsMacOS() && architecture == Architecture.X64)
        {
            return "osx-x64";
        }

        if (OperatingSystem.IsLinux() && architecture == Architecture.X64)
        {
            return "linux-x64";
        }

        if (OperatingSystem.IsWindows() && architecture == Architecture.X64)
        {
            return "win-x64";
        }
        throw OrchestrateException.Usage($"No self-contained release asset is available for {RuntimeInformation.OSDescription} / {architecture}.");
    }
}
