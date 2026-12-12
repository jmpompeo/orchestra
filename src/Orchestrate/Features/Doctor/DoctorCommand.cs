using Orchestrate.Shared;
using Orchestrate.Shared.Assets;

namespace Orchestrate.Features.Doctor;

public sealed record DoctorOptions;

// prints the paths the cli will use and the skills it bundles
public sealed class DoctorCommand(RunContext run)
{
    public Task<ExitCode> RunAsync(DoctorOptions options, CancellationToken ct)
    {
        var output = run.Env.Out;
        output.WriteLine($"Home: {run.Paths.Home}");
        output.WriteLine($"State: {run.Paths.StatePath}");
        output.WriteLine($"Bundled skills: {string.Join(", ", new AssetStore().SkillNames)}");
        output.WriteLine("Release updates: anonymous HTTPS; GitHub CLI authentication is not required.");
        return Task.FromResult(ExitCode.Success);
    }
}
