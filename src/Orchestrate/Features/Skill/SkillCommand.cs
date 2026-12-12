using Orchestrate.Shared;

namespace Orchestrate.Features.Skill;

public sealed record SkillOptions;

// prints the agent skill embedded from Skill/SKILL.md
public sealed class SkillCommand(RunContext run)
{
    const string RESOURCE_NAME = "SKILL.md";

    public Task<ExitCode> RunAsync(SkillOptions options, CancellationToken ct)
    {
        using var stream = typeof(SkillCommand).Assembly.GetManifestResourceStream(RESOURCE_NAME)
            ?? throw new OrchestrateException("the skill is not embedded in this build");
        using var reader = new StreamReader(stream);
        run.Env.Out.Write(reader.ReadToEnd());
        return Task.FromResult(ExitCode.Success);
    }
}
