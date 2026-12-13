using System.Runtime.InteropServices;
using Orchestrate.Shared;

namespace Orchestrate.Features.Update;

public enum PlatformOs
{
    Windows,
    Linux,
    MacOs,
    Other,
}

// the release asset suffix for this machine
public static class RuntimeIds
{
    public static string Current() => For(CurrentOs(), RuntimeInformation.ProcessArchitecture, RuntimeInformation.OSDescription);

    public static PlatformOs CurrentOs() =>
        OperatingSystem.IsWindows() ? PlatformOs.Windows
        : OperatingSystem.IsLinux() ? PlatformOs.Linux
        : OperatingSystem.IsMacOS() ? PlatformOs.MacOs
        : PlatformOs.Other;

    public static string For(PlatformOs os, Architecture architecture, string osDescription) => (os, architecture) switch
    {
        (PlatformOs.MacOs, Architecture.Arm64) => "osx-arm64",
        (PlatformOs.MacOs, Architecture.X64) => "osx-x64",
        (PlatformOs.Linux, Architecture.X64) => "linux-x64",
        (PlatformOs.Windows, Architecture.X64) => "win-x64",
        _ => throw OrchestrateException.Usage($"No self-contained release asset is available for {osDescription} / {architecture}."),
    };
}
