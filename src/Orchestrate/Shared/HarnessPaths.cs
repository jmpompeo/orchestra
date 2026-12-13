using Orchestrate.Cli;
using Orchestrate.Shared.Tools;

namespace Orchestrate.Shared;

// where the cli installs to and where it keeps its ownership record
public sealed class HarnessPaths(string home, string statePath)
{
    const string HOME_VARIABLE = "AGENT_HARNESS_HOME";
    const string STATE_VARIABLE = "AGENT_HARNESS_STATE_HOME";
    const string XDG_STATE_VARIABLE = "XDG_STATE_HOME";
    const string STATE_FOLDER = "agent-harness";
    const string STATE_FILE = "state.json";

    public string Home => home;

    public string StatePath => statePath;

    // kept from previous implementation: an empty variable still counts as set, only a missing one falls through
    public static HarnessPaths From(CliEnvironment env)
    {
        var home = env.GetVariable(HOME_VARIABLE) ?? env.UserProfile;
        var stateRoot = env.GetVariable(STATE_VARIABLE) ??
            (OperatingSystem.IsWindows()
                ? Path.Combine(env.LocalAppData, STATE_FOLDER)
                : Path.Combine(env.GetVariable(XDG_STATE_VARIABLE) ?? Path.Combine(home, ".local", "state"), STATE_FOLDER));
        return new HarnessPaths(home, Path.Combine(stateRoot, STATE_FILE));
    }

    public string ToolRoot(Tool tool) => tool == Tool.Codex ? Path.Combine(home, ".codex") : Path.Combine(home, ".claude");

    public IReadOnlyList<string> SkillRoots(Tool tools)
    {
        var roots = new List<string>();
        if (tools.HasFlag(Tool.Codex))
        {
            roots.Add(Path.Combine(home, ".agents", "skills"));
        }

        if (tools.HasFlag(Tool.Claude))
        {
            roots.Add(Path.Combine(home, ".claude", "skills"));
        }
        return roots;
    }
}
