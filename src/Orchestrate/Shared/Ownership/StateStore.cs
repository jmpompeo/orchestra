using System.Text.Json;
using Orchestrate.Shared.Files;
using Orchestrate.Shared.Json;

namespace Orchestrate.Shared.Ownership;

public sealed class StateStore(string statePath)
{
    public string FilePath => statePath;

    public StateDocument Load()
    {
        if (!File.Exists(statePath))
        {
            return StateDocument.Empty();
        }

        try
        {
            var state = JsonSerializer.Deserialize(File.ReadAllText(statePath), OrchestrateJson.Default.StateDocument) ?? StateDocument.Empty();
            var files = new Dictionary<string, string>(PathRules.Comparer);
            foreach (var (path, hash) in state.Files)
            {
                if (files.TryGetValue(path, out var existing) && existing != hash)
                {
                    throw OrchestrateException.Usage($"State file has conflicting ownership records for {path}: {statePath}. Review the records before re-running; configuration was not changed.");
                }
                files[path] = hash;
            }
            return state with { Files = files };
        }
        catch (JsonException)
        {
            throw OrchestrateException.Usage($"State file is invalid JSON: {statePath}. Move it aside after reviewing it; configuration was not changed.");
        }
    }

    public void Save(StateDocument state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(statePath)!);
        File.WriteAllText(statePath, JsonSerializer.Serialize(state, OrchestrateJson.Default.StateDocument));
    }
}
