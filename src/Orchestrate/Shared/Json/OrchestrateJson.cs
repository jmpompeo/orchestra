using System.Text.Json.Serialization;
using Orchestrate.Shared.Ownership;

namespace Orchestrate.Shared.Json;

// every json shape the cli reads or writes goes through this source-generated context.
// kept from previous implementation: default property names and the default encoder, indented, so state.json stays byte-identical
[JsonSerializable(typeof(StateDocument))]
[JsonSourceGenerationOptions(WriteIndented = true)]
public partial class OrchestrateJson : JsonSerializerContext;
