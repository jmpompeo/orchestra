using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orchestrate.Features.Heartbeat;

// the state file and `status` output. Web defaults reproduce the bytes the reflection serializer wrote:
// camelCase, default (html safe) encoder, no indent, nulls written, dictionary keys untouched
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(HeartbeatState))]
[JsonSerializable(typeof(HeartbeatSummary))]
public partial class HeartbeatJson : JsonSerializerContext;

// the report input file: unknown members fail and names are case sensitive
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, PropertyNameCaseInsensitive = false)]
[JsonSerializable(typeof(HeartbeatSnapshot))]
public partial class SnapshotInputJson : JsonSerializerContext;
