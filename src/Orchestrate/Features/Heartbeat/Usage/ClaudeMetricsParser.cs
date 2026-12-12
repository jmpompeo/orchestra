using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

// pure: an OTLP/HTTP JSON metrics body in, token series for one session out
static class ClaudeMetricsParser
{
    const string TOKEN_METRIC = "claude_code.token.usage";
    const int MAX_JSON_DEPTH = 64;
    const double MAX_SAFE_INTEGER = 9_007_199_254_740_991d;

    public static IReadOnlyList<ClaudeUsageSample> Parse(ReadOnlyMemory<byte> payload, string expectedSessionId)
    {
        using var document = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = MAX_JSON_DEPTH });
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("OTLP request must be an object.");
        }

        var samples = new List<ClaudeUsageSample>();
        if (!TryArray(root, "resourceMetrics", out var resources))
        {
            return samples;
        }

        foreach (var resource in resources.EnumerateArray())
        {
            if (resource.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var resourceAttributes = TryObject(resource, "resource", out var resourceInfo)
                ? AttributeKey(resourceInfo)
                : "";
            if (!TryArray(resource, "scopeMetrics", out var scopes))
            {
                continue;
            }

            foreach (var scope in scopes.EnumerateArray())
            {
                if (scope.ValueKind != JsonValueKind.Object || !TryArray(scope, "metrics", out var metrics))
                {
                    continue;
                }

                foreach (var metric in metrics.EnumerateArray())
                {
                    if (metric.ValueKind != JsonValueKind.Object || !StringProperty(metric, "name", TOKEN_METRIC))
                    {
                        continue;
                    }

                    if (!TryObject(metric, "sum", out var sum) || !IsCumulative(sum))
                    {
                        throw new InvalidDataException("Claude token usage must use cumulative temporality.");
                    }

                    if (!TryArray(sum, "dataPoints", out var points))
                    {
                        continue;
                    }

                    foreach (var point in points.EnumerateArray())
                    {
                        if (point.ValueKind != JsonValueKind.Object)
                        {
                            continue;
                        }

                        var attributes = ReadAttributes(point);
                        if (!attributes.TryGetValue("session.id", out var sessionId) ||
                            !string.Equals(sessionId, expectedSessionId, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (!attributes.TryGetValue("type", out var type) || type is not ("input" or "output" or "cacheRead" or "cacheCreation"))
                        {
                            throw new InvalidDataException("Claude token sample has an unknown type.");
                        }

                        if (!TryTokenCount(point, out var tokens))
                        {
                            throw new InvalidDataException("Claude token sample requires a nonnegative integer count.");
                        }

                        if (!TryPositiveLong(point, "timeUnixNano", out var end))
                        {
                            throw new InvalidDataException("Claude token sample requires a valid end time.");
                        }

                        if (!TryPositiveLong(point, "startTimeUnixNano", out var start))
                        {
                            throw new InvalidDataException("Claude cumulative token sample requires a valid start time.");
                        }

                        if (start > end)
                        {
                            throw new InvalidDataException("Claude token sample has an invalid time window.");
                        }

                        var identity = resourceAttributes + "|" + AttributeKey(attributes) + "|" + start.ToString(CultureInfo.InvariantCulture);
                        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
                        samples.Add(new ClaudeUsageSample(Convert.ToHexString(hash).ToLowerInvariant(), sessionId, tokens));
                    }
                }
            }
        }
        return samples;
    }

    static bool IsCumulative(JsonElement sum) =>
        sum.TryGetProperty("aggregationTemporality", out var value) &&
        (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number == 2 ||
         value.ValueKind == JsonValueKind.String && value.GetString() is "2" or "AGGREGATION_TEMPORALITY_CUMULATIVE");

    static bool TryArray(JsonElement parent, string name, out JsonElement value) =>
        parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Array;

    static bool TryObject(JsonElement parent, string name, out JsonElement value) =>
        parent.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Object;

    static bool StringProperty(JsonElement parent, string name, string expected) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() == expected;

    static bool TryPositiveLong(JsonElement parent, string name, out long value) =>
        TryNonnegativeLong(parent, name, out value) && value > 0;

    static bool TryTokenCount(JsonElement point, out long value)
    {
        if (TryNonnegativeLong(point, "asInt", out value))
        {
            return true;
        }

        value = 0;
        if (!point.TryGetProperty("asDouble", out var field) || field.ValueKind != JsonValueKind.Number ||
            !field.TryGetDouble(out var number) || !double.IsFinite(number) || number < 0 ||
            number > MAX_SAFE_INTEGER || Math.Truncate(number) != number)
        {
            return false;
        }

        value = (long)number;
        return true;
    }

    static bool TryNonnegativeLong(JsonElement parent, string name, out long value)
    {
        value = 0;
        if (!parent.TryGetProperty(name, out var field))
        {
            return false;
        }

        if (field.ValueKind == JsonValueKind.Number)
        {
            return field.TryGetInt64(out value) && value >= 0;
        }

        return field.ValueKind == JsonValueKind.String && long.TryParse(field.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 0;
    }

    static Dictionary<string, string> ReadAttributes(JsonElement parent)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!TryArray(parent, "attributes", out var items))
        {
            return result;
        }

        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("key", out var key) || key.ValueKind != JsonValueKind.String ||
                !TryObject(item, "value", out var value))
            {
                continue;
            }

            var name = key.GetString();
            if (string.IsNullOrEmpty(name) || result.ContainsKey(name))
            {
                continue;
            }

            if (value.TryGetProperty("stringValue", out var text) && text.ValueKind == JsonValueKind.String)
            {
                result.Add(name, text.GetString()!);
            }
            else if (value.TryGetProperty("intValue", out var number) && number.ValueKind == JsonValueKind.String)
            {
                result.Add(name, number.GetString()!);
            }
            else if (value.TryGetProperty("boolValue", out var boolean) && boolean.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                result.Add(name, boolean.GetBoolean() ? "true" : "false");
            }
        }
        return result;
    }

    static string AttributeKey(JsonElement parent) => AttributeKey(ReadAttributes(parent));

    static string AttributeKey(IReadOnlyDictionary<string, string> attributes)
    {
        var result = new StringBuilder();
        foreach (var pair in attributes.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            result.Append(pair.Key.Length).Append(':').Append(pair.Key);
            result.Append(pair.Value.Length).Append(':').Append(pair.Value);
        }
        return result.ToString();
    }
}
