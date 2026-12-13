namespace Orchestrate.Cli.Arguments;

// the flags a config command can read. each command accepts only the ones it uses
[Flags]
public enum ConfigOption
{
    None = 0,
    Tools = 1,
    DryRun = 2,
    Backup = 4,
    Apply = 8,
    Print = 16,
}
