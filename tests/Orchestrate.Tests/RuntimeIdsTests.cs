using System.Runtime.InteropServices;
using Orchestrate.Features.Update;
using Orchestrate.Shared;

namespace Orchestrate.Tests;

public class RuntimeIdsTests
{
    [Test]
    [Arguments(PlatformOs.MacOs, Architecture.Arm64, "osx-arm64")]
    [Arguments(PlatformOs.MacOs, Architecture.X64, "osx-x64")]
    [Arguments(PlatformOs.Linux, Architecture.X64, "linux-x64")]
    [Arguments(PlatformOs.Windows, Architecture.X64, "win-x64")]
    public async Task Each_supported_machine_maps_to_its_release_suffix(PlatformOs os, Architecture architecture, string expected)
    {
        await Assert.That(RuntimeIds.For(os, architecture, "any")).IsEqualTo(expected);
    }

    [Test]
    [Arguments(PlatformOs.Linux, Architecture.Arm64)]
    [Arguments(PlatformOs.Linux, Architecture.X86)]
    [Arguments(PlatformOs.Windows, Architecture.Arm64)]
    [Arguments(PlatformOs.Windows, Architecture.X86)]
    [Arguments(PlatformOs.MacOs, Architecture.X86)]
    [Arguments(PlatformOs.Other, Architecture.X64)]
    public async Task Everything_else_is_a_usage_error_naming_the_machine(PlatformOs os, Architecture architecture)
    {
        var error = Assert.Throws<OrchestrateException>(() => RuntimeIds.For(os, architecture, "Plan 9 4"));

        await Assert.That(error.Message).IsEqualTo($"No self-contained release asset is available for Plan 9 4 / {architecture}.");
        await Assert.That(error.ExitCode).IsEqualTo(ExitCode.Usage);
    }

    [Test]
    public async Task The_machine_running_the_tests_is_supported_or_fails_the_same_way()
    {
        try
        {
            await Assert.That(RuntimeIds.Current()).IsEqualTo(RuntimeIds.For(RuntimeIds.CurrentOs(), RuntimeInformation.ProcessArchitecture, RuntimeInformation.OSDescription));
        }
        catch (OrchestrateException e)
        {
            await Assert.That(e.Message).Contains(RuntimeInformation.OSDescription);
        }
    }
}
