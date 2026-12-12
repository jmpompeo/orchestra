namespace Orchestrate.Features.Heartbeat;

// one cumulative token counter series from a Claude OTLP export
sealed record ClaudeUsageSample(string SeriesId, string SessionId, long Tokens);
