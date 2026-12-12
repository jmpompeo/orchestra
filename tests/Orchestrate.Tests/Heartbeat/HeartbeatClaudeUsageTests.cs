using System.Net;
using System.Net.Sockets;
using System.Text;
using Orchestrate.Features.Heartbeat;
using XenoAtom.CommandLine;

namespace Orchestrate.Tests.Heartbeat;

// the OTLP receiver behind collect-claude: pure parsing, then the real loopback listener
public class HeartbeatClaudeUsageTests
{
    const string SESSION = "5f1d9a3e-7c42-4b8a-9e10-2d6c4f8a1b73";

    static string Metrics(string sessionId, string type, long cumulative, long start = 1000, string temporality = "2") => $$$"""
        {"resourceMetrics":[{"resource":{"attributes":[{"key":"service.name","value":{"stringValue":"claude-code"}}]},
        "scopeMetrics":[{"metrics":[{"name":"claude_code.token.usage","sum":{"aggregationTemporality":{{{temporality}}},
        "dataPoints":[{"attributes":[{"key":"session.id","value":{"stringValue":"{{{sessionId}}}"}},{"key":"type","value":{"stringValue":"{{{type}}}"}}],
        "startTimeUnixNano":"{{{start}}}","timeUnixNano":"{{{start + 1000}}}","asInt":"{{{cumulative}}}"}]}}]}]}]}
        """;

    static IReadOnlyList<ClaudeUsageSample> Parse(string body, string session = SESSION) =>
        ClaudeMetricsParser.Parse(Encoding.UTF8.GetBytes(body), session);

    [Test]
    public async Task A_cumulative_counter_for_the_session_becomes_one_series()
    {
        var samples = Parse(Metrics(SESSION, "input", 150));

        await Assert.That(samples.Count).IsEqualTo(1);
        await Assert.That(samples[0].SessionId).IsEqualTo(SESSION);
        await Assert.That(samples[0].Tokens).IsEqualTo(150);
        await Assert.That(samples[0].SeriesId.Length).IsEqualTo(64);
    }

    [Test]
    public async Task The_same_series_keeps_its_id_as_the_counter_grows_and_types_differ()
    {
        var first = Parse(Metrics(SESSION, "input", 150))[0];
        var grown = Parse(Metrics(SESSION, "input", 400))[0];
        var other = Parse(Metrics(SESSION, "output", 150))[0];
        var restarted = Parse(Metrics(SESSION, "input", 150, start: 5000))[0];

        await Assert.That(grown.SeriesId).IsEqualTo(first.SeriesId);
        await Assert.That(other.SeriesId).IsNotEqualTo(first.SeriesId);
        await Assert.That(restarted.SeriesId).IsNotEqualTo(first.SeriesId);
    }

    [Test]
    public async Task Other_sessions_are_dropped()
    {
        var samples = Parse(Metrics("someone-else", "input", 150));

        await Assert.That(samples.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Delta_temporality_is_refused()
    {
        var parse = () => Parse(Metrics(SESSION, "input", 150, temporality: "1"));

        await Assert.That(parse).Throws<InvalidDataException>().WithMessage("Claude token usage must use cumulative temporality.");
    }

    [Test]
    public async Task An_unknown_token_type_is_refused()
    {
        var parse = () => Parse(Metrics(SESSION, "bogus", 150));

        await Assert.That(parse).Throws<InvalidDataException>().WithMessage("Claude token sample has an unknown type.");
    }

    [Test]
    public async Task The_ledger_keeps_the_maximum_per_series_so_repeats_never_double_count()
    {
        var state = new HeartbeatState { BoundSessionId = SESSION };
        var now = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
        var input = Parse(Metrics(SESSION, "input", 150))[0];
        var output = Parse(Metrics(SESSION, "output", 50))[0];

        UsageLedger.ApplyClaudeSeries(state, SESSION, [input, output], now);
        UsageLedger.ApplyClaudeSeries(state, SESSION, [input with { Tokens = 90 }], now);
        UsageLedger.ApplyClaudeSeries(state, SESSION, [input with { Tokens = 200 }], now.AddMinutes(1));

        await Assert.That(state.TokensUsed).IsEqualTo(250);
        await Assert.That(state.UsageSource).IsEqualTo("claude-otel");
        await Assert.That(state.UsageUpdatedAt).IsEqualTo(now.AddMinutes(1));
    }

    [Test]
    public async Task The_ledger_refuses_a_run_measured_by_another_source()
    {
        var state = new HeartbeatState { UsageSource = "cursor-sdk" };

        var apply = () => UsageLedger.ApplyClaudeSeries(state, SESSION, [new ClaudeUsageSample("a", SESSION, 1)], DateTimeOffset.UnixEpoch);

        await Assert.That(apply).Throws<InvalidOperationException>().WithMessage("Run usage is already measured by a different source.");
    }

    [Test]
    public async Task The_collector_listens_on_loopback_and_records_posted_counters()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        await hb.Hb("bind", "--dir", hb.RunDir, "--session-id", SESSION);
        var port = FreePort();
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var stop = new CancellationTokenSource();
        var command = HeartbeatCli.Create(hb.CreateEnv(output, error, ""), stop.Token, _ => { }, Repo.DashboardTemplate);
        var app = new CommandApp("orchestrate") { command };
        var collector = Task.Run(async () => await app.RunAsync(["heartbeat", "collect-claude", "--dir", hb.RunDir, "--session-id", SESSION, "--port", port.ToString()]));
        await WaitFor(() => output.ToString().Contains("ready", StringComparison.Ordinal), collector);
        using var http = new HttpClient();
        var url = $"http://127.0.0.1:{port}/v1/metrics";

        var first = await Post(http, url, Metrics(SESSION, "input", 150));
        var again = await Post(http, url, Metrics(SESSION, "input", 150));
        var output2 = await Post(http, url, Metrics(SESSION, "output", 50));
        var wrongMedia = await http.PostAsync(url, new StringContent("{}", Encoding.UTF8, "text/plain"));
        var wrongPath = await Post(http, $"http://127.0.0.1:{port}/nope", "{}");
        var delta = await Post(http, url, Metrics(SESSION, "input", 1, temporality: "1"));
        await stop.CancelAsync();
        var exit = await collector;
        var summary = await hb.StatusAsync();

        await Assert.That(output.ToString()).IsEqualTo($"Claude usage collector ready on 127.0.0.1:{port}{Environment.NewLine}");
        await Assert.That(first).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(output2).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(wrongMedia.StatusCode).IsEqualTo(HttpStatusCode.UnsupportedMediaType);
        await Assert.That(wrongPath).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(delta).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(exit).IsEqualTo(0);
        await Assert.That(summary.GetProperty("tokensUsed").GetInt64()).IsEqualTo(200);
        await Assert.That(summary.GetProperty("usageSource").GetString()).IsEqualTo("claude-otel");
    }

    [Test]
    public async Task A_port_that_is_already_taken_fails_with_the_legacy_message()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        using var taken = new TcpListener(IPAddress.Loopback, 0);
        taken.Start();
        var port = ((IPEndPoint)taken.LocalEndpoint).Port;

        var run = await hb.Hb("collect-claude", "--dir", hb.RunDir, "--session-id", SESSION, "--port", port.ToString());

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).StartsWith($"Error: Claude usage collector could not bind loopback port {port}: ");
    }

    [Test]
    public async Task A_port_above_the_range_is_refused()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var run = await hb.Hb("collect-claude", "--dir", hb.RunDir, "--session-id", SESSION, "--port", "70000");

        await Assert.That(run.Stderr).IsEqualTo("Error: --port must be at most 65535." + Environment.NewLine);
    }

    static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    static async Task<HttpStatusCode> Post(HttpClient http, string url, string body)
    {
        using var response = await http.PostAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));
        return response.StatusCode;
    }

    static async Task WaitFor(Func<bool> ready, Task running)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!ready())
        {
            if (running.IsCompleted || DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("collector did not become ready");
            }

            await Task.Delay(20);
        }
    }
}
