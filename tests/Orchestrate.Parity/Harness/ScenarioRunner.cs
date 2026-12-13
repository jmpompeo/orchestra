using System.Text;

namespace Orchestrate.Parity;

// runs a scenario against the exe under test and renders everything observable as one golden text
public static class ScenarioRunner
{
    const int MAX_SHOWN_STDIN = 4096;

    public static async Task<string> RenderAsync(Scenario scenario)
    {
        using var sandbox = Sandbox.Create();
        var normalizer = new Normalizer(sandbox);
        var output = new StringBuilder();
        output.AppendLine("scenario: " + scenario.Id);
        output.AppendLine("deltas: " + (scenario.Deltas.Count == 0 ? "(none)" : string.Join(", ", scenario.Deltas)));
        scenario.Seed?.Invoke(sandbox);
        var previous = new SortedDictionary<string, TreeEntry>(StringComparer.Ordinal);
        var current = TreeCapture.Take(sandbox, normalizer);
        if (current.Count > 0)
        {
            output.AppendLine().AppendLine("== seed");
            AppendChanges(output, previous, current);
            previous = current;
        }
        var number = 0;
        foreach (var step in scenario.Steps)
        {
            number++;
            output.AppendLine().Append("== step ").Append(number).Append(": ").AppendLine(step.Kind == StepKind.Setup ? "setup " + step.Label : step.Kind == StepKind.Collector ? "collector" : "run");
            if (step.Kind == StepKind.Setup)
            {
                step.Action!(sandbox);
            }
            else
            {
                output.AppendLine("args: " + string.Join(' ', step.Args.Select(Quote)));
                foreach (var (name, value) in step.Env ?? new Dictionary<string, string>())
                {
                    output.AppendLine($"env: {name}={(value.Length == 0 ? "(empty)" : value)}");
                }
                if (step.Stdin is not null)
                {
                    if (step.Stdin.Length > MAX_SHOWN_STDIN)
                    {
                        output.AppendLine($"stdin: ({step.Stdin.Length} chars, sha256={Sandbox.HashText(step.Stdin)})");
                    }
                    else
                    {
                        TextView.Block(output, "", "stdin", step.Stdin);
                    }
                }
                var outcome = step.Kind == StepKind.Collector
                    ? await ChildRunner.RunCollectorAsync(sandbox, step.Args, step.Probes!)
                    : await ChildRunner.RunAsync(sandbox, step.Args, step.Stdin is null ? null : sandbox.Expand(step.Stdin), step.Env);
                AppendOutcome(output, outcome, step, normalizer);
            }
            current = TreeCapture.Take(sandbox, normalizer);
            output.AppendLine("tree changes:");
            var before = output.Length;
            AppendChanges(output, previous, current);
            if (output.Length == before)
            {
                output.AppendLine("  (none)");
            }
            previous = current;
        }
        output.AppendLine().AppendLine("== final tree");
        foreach (var entry in current.Values)
        {
            AppendEntry(output, "", entry);
        }
        return output.ToString();
    }

    static void AppendOutcome(StringBuilder output, RunOutcome outcome, Step step, Normalizer normalizer)
    {
        output.AppendLine("exit: " + (outcome.ExitCode is int code ? code.ToString(System.Globalization.CultureInfo.InvariantCulture) : "(killed by harness after probes)"));
        var stdout = normalizer.Apply(outcome.Stdout);
        var stderr = normalizer.Apply(outcome.Stderr);
        if (step.StderrFirstLineOnly)
        {
            stderr = stderr.Split('\n')[0].TrimEnd('\r') + "\n";
        }
        TextView.Block(output, "", "stdout", stdout);
        TextView.Block(output, "", step.StderrFirstLineOnly ? "stderr (first line only)" : "stderr", stderr);
        foreach (var probe in outcome.Probes)
        {
            output.AppendLine("probe " + normalizer.Apply(probe));
        }
    }

    static void AppendChanges(StringBuilder output, SortedDictionary<string, TreeEntry> before, SortedDictionary<string, TreeEntry> after)
    {
        foreach (var (rel, entry) in after)
        {
            if (!before.TryGetValue(rel, out var old))
            {
                output.Append("  + ").Append(rel).Append("  ").AppendLine(entry.Summary);
            }
            else if (old.Summary != entry.Summary || old.Content != entry.Content)
            {
                output.Append("  ~ ").Append(rel).Append("  ").AppendLine(entry.Summary);
            }
        }
        foreach (var rel in before.Keys.Where(rel => !after.ContainsKey(rel)))
        {
            output.Append("  - ").AppendLine(rel);
        }
    }

    static void AppendEntry(StringBuilder output, string indent, TreeEntry entry)
    {
        output.Append(indent).Append(entry.Rel).Append("  ").AppendLine(entry.Summary);
        if (entry.Content is not null)
        {
            TextView.Block(output, indent + "    ", "content", entry.Content);
        }
    }

    static string Quote(string arg)
    {
        return arg.Length == 0 || arg.Any(char.IsWhiteSpace) ? "\"" + arg + "\"" : arg;
    }
}
