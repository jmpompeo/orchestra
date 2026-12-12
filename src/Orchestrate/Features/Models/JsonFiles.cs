using System.Text.Json;
using Orchestrate.Shared;

namespace Orchestrate.Features.Models;

static class JsonFiles
{
    // malformed json is a user error, reported like every other rejected input
    public static JsonDocument Parse(string path)
    {
        try
        {
            return JsonDocument.Parse(File.ReadAllText(path));
        }
        catch (JsonException ex)
        {
            throw OrchestrateException.Usage(ex.Message);
        }
    }
}
