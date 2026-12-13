namespace Orchestrate.Parity;

public enum StepKind { Run, Setup, Collector }

public sealed record Step(
    StepKind Kind,
    string Label,
    string[] Args,
    string? Stdin = null,
    Action<Sandbox>? Action = null,
    IReadOnlyList<HttpProbe>? Probes = null,
    bool StderrFirstLineOnly = false,
    IReadOnlyDictionary<string, string>? Env = null);

// one black-box case: seed a sandbox, run one or more commands, golden the observable result
public sealed class Scenario
{
    public required string Id { get; init; }
    public IReadOnlyList<string> Deltas { get; init; } = [];
    public Action<Sandbox>? Seed { get; init; }
    public IReadOnlyList<Step> Steps { get; init; } = [];

    public override string ToString()
    {
        return Id;
    }
}

public sealed class ScenarioBuilder(string id)
{
    readonly List<Step> steps = [];
    readonly List<string> deltas = [];
    Action<Sandbox>? seed;

    public static ScenarioBuilder New(string id)
    {
        return new ScenarioBuilder(id);
    }

    public ScenarioBuilder Seed(Action<Sandbox> action)
    {
        seed = action;
        return this;
    }

    public ScenarioBuilder Expect(params string[] deltaIds)
    {
        deltas.AddRange(deltaIds);
        return this;
    }

    public ScenarioBuilder Run(params string[] args)
    {
        steps.Add(new Step(StepKind.Run, "run", args));
        return ImplyDeltas(args);
    }

    public ScenarioBuilder RunIn(string stdin, params string[] args)
    {
        steps.Add(new Step(StepKind.Run, "run", args, stdin));
        return ImplyDeltas(args);
    }

    // a delta that changes a line every run of a command prints is declared by running that command,
    // so the scenarios that only install do not each repeat it
    ScenarioBuilder ImplyDeltas(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "install", StringComparison.OrdinalIgnoreCase) && !deltas.Contains(Deltas.SUMMARY_SPACE))
        {
            deltas.Add(Deltas.SUMMARY_SPACE);
        }
        return this;
    }

    // run with some of the sandbox's variables replaced, an empty string meaning set but empty
    public ScenarioBuilder RunWithEnv(IReadOnlyDictionary<string, string> env, params string[] args)
    {
        steps.Add(new Step(StepKind.Run, "run", args, Env: env));
        return ImplyDeltas(args);
    }

    // for crashes whose stack trace carries build paths: keep the first stderr line only
    public ScenarioBuilder RunCrash(params string[] args)
    {
        steps.Add(new Step(StepKind.Run, "run", args, StderrFirstLineOnly: true));
        return this;
    }

    public ScenarioBuilder Do(string label, Action<Sandbox> action)
    {
        steps.Add(new Step(StepKind.Setup, label, [], Action: action));
        return this;
    }

    public ScenarioBuilder Collector(IReadOnlyList<HttpProbe> probes, params string[] args)
    {
        steps.Add(new Step(StepKind.Collector, "collector", args, Probes: probes));
        return this;
    }

    public Scenario Build()
    {
        return new Scenario { Id = id, Deltas = deltas, Seed = seed, Steps = steps };
    }

    public static implicit operator Scenario(ScenarioBuilder builder)
    {
        return builder.Build();
    }
}
