namespace Orchestrate.Shared;

// the legacy cli exited 2 for bad arguments and for every other failure it reported, so both are Usage
public enum ExitCode
{
    Success = 0,
    Failed = 1,
    Usage = 2,
    Aborted = 3,
    Declined = 4,
}
