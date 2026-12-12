namespace Orchestrate.Shared.Tools;

[Flags]
public enum Tool
{
    None = 0,
    Codex = 1,
    Claude = 2,
    Cursor = 4,
    All = Codex | Claude | Cursor,
}
