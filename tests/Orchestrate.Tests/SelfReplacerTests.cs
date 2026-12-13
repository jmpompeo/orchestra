using System.Runtime.Versioning;
using Orchestrate.Features.Update;

namespace Orchestrate.Tests;

public class SelfReplacerTests
{
    [Test]
    [SkipOnWindows]
    public async Task Unix_replace_overwrites_the_running_file_with_the_download()
    {
        using var temp = TempDir.Create();
        var self = temp.Write("orchestrate", "old build");
        var candidate = temp.Write("download/orchestrate", "new build");

        SelfReplacer.Replace(candidate, self);

        await Assert.That(File.ReadAllText(self)).IsEqualTo("new build");
        await Assert.That(File.ReadAllText(candidate)).IsEqualTo("new build");
        await Assert.That(File.Exists(self + ".new")).IsFalse();
    }

    [Test]
    [SkipOnWindows]
    [UnsupportedOSPlatform("windows")]
    public async Task Unix_replace_leaves_the_new_file_executable()
    {
        using var temp = TempDir.Create();
        var self = temp.Write("orchestrate", "old build");
        var candidate = temp.Write("download/orchestrate", "new build");
        File.SetUnixFileMode(candidate, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute);

        SelfReplacer.Replace(candidate, self);

        await Assert.That(File.GetUnixFileMode(self).HasFlag(UnixFileMode.UserExecute)).IsTrue();
        await Assert.That(File.GetUnixFileMode(self)).IsEqualTo(File.GetUnixFileMode(candidate));
    }

    [Test]
    [SkipOnWindows]
    public async Task Unix_replace_creates_the_target_when_it_is_missing()
    {
        using var temp = TempDir.Create();
        var self = Path.Combine(temp.Path, "orchestrate");
        var candidate = temp.Write("download/orchestrate", "new build");

        SelfReplacer.Replace(candidate, self);

        await Assert.That(File.ReadAllText(self)).IsEqualTo("new build");
    }
}

public sealed class SkipOnWindowsAttribute : SkipAttribute
{
    public SkipOnWindowsAttribute() : base("the unix branch of the replacer") { }

    public override Task<bool> ShouldSkip(TestRegisteredContext context) => Task.FromResult(OperatingSystem.IsWindows());
}
