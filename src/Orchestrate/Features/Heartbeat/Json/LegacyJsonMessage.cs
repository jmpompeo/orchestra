using System.Text.RegularExpressions;

namespace Orchestrate.Features.Heartbeat;

// kept from previous implementation: callers read the System.Text.Json message of a bad report verbatim.
// the source generator words two things differently from the reflection serializer, so they are mapped back:
// the type names (they were AgentHarness.*) and the target type of a bad string property (the owner type
// instead of System.String)
static partial class LegacyJsonMessage
{
    const string TYPE_NAMESPACE = "Orchestrate.Features.Heartbeat.";
    const string LEGACY_TYPE_NAMESPACE = "AgentHarness.";

    [GeneratedRegex(@"converted to AgentHarness\.(?:HeartbeatSnapshot|SnapshotTask|SnapshotAction)\. Path: (\$\S*\.(?:outcome|phase|current|next|implementation|validation|outcomeStatus|outcomeEvidence|id|name|state|evidence|needed|blocks)) \|")]
    private static partial Regex StringPropertyTarget();

    public static string Restore(string message)
    {
        var named = message.Replace(TYPE_NAMESPACE, LEGACY_TYPE_NAMESPACE, StringComparison.Ordinal);
        return StringPropertyTarget().Replace(named, "converted to System.String. Path: $1 |");
    }
}
