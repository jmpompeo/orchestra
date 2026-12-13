using System.Net;
using System.Text.Json;

namespace Orchestrate.Features.Heartbeat;

// receives Claude Code's OTLP/HTTP JSON token counter on loopback. the caller records per-series
// cumulative maxima so repeated exports cannot count twice
static class ClaudeUsageCollector
{
    const int MAX_REQUEST_BYTES = 4 * 1024 * 1024;
    const int READ_CHUNK_BYTES = 16 * 1024;
    const int MIN_PORT = 1;
    const int MAX_PORT = 65535;
    const string METRICS_PATH = "/v1/metrics";

    public static async Task RunAsync(
        int port,
        string expectedSessionId,
        Func<IReadOnlyList<ClaudeUsageSample>, CancellationToken, Task> accept,
        TextWriter error,
        CancellationToken cancellationToken,
        Action? onReady = null)
    {
        if (port is < MIN_PORT or > MAX_PORT)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        if (!Validation.ValidRunId(expectedSessionId))
        {
            throw new ArgumentException("A valid Claude session ID is required.", nameof(expectedSessionId));
        }

        ArgumentNullException.ThrowIfNull(accept);

        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        onReady?.Invoke();
        using var cancellation = cancellationToken.Register(listener.Stop);
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync(); }
            catch (HttpListenerException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { break; }
            await HandleAsync(context, expectedSessionId, accept, error, cancellationToken);
        }
    }

    static async Task HandleAsync(
        HttpListenerContext context,
        string expectedSessionId,
        Func<IReadOnlyList<ClaudeUsageSample>, CancellationToken, Task> accept,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        var response = context.Response;
        response.ContentType = "application/json";
        try
        {
            if (context.Request.HttpMethod != "POST" || context.Request.Url?.AbsolutePath != METRICS_PATH)
            {
                response.StatusCode = (int)HttpStatusCode.NotFound;
                return;
            }
            if (!string.Equals(context.Request.ContentType?.Split(';', 2)[0].Trim(), "application/json", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(context.Request.Headers["Content-Encoding"]))
            {
                response.StatusCode = (int)HttpStatusCode.UnsupportedMediaType;
                return;
            }
            if (context.Request.ContentLength64 > MAX_REQUEST_BYTES)
            {
                response.StatusCode = (int)HttpStatusCode.RequestEntityTooLarge;
                return;
            }
            var payload = await ReadLimitedAsync(context.Request.InputStream, cancellationToken);
            await accept(ClaudeMetricsParser.Parse(payload, expectedSessionId), cancellationToken);
            response.StatusCode = (int)HttpStatusCode.OK;
            await response.OutputStream.WriteAsync("{}"u8.ToArray(), cancellationToken);
        }
        catch (InvalidDataException)
        {
            response.StatusCode = (int)HttpStatusCode.BadRequest;
        }
        catch (JsonException)
        {
            response.StatusCode = (int)HttpStatusCode.BadRequest;
        }
        catch (IOException)
        {
            response.StatusCode = (int)HttpStatusCode.RequestEntityTooLarge;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        }
        catch (Exception ex)
        {
            // a failed state write must make the exporter retry this batch
            error.WriteLine($"Claude usage collector could not record a telemetry batch: {ex.Message}");
            response.StatusCode = (int)HttpStatusCode.InternalServerError;
        }
        finally
        {
            try { response.Close(); }
            catch (HttpListenerException) { }
            catch (ObjectDisposedException) { }
        }
    }

    static async Task<byte[]> ReadLimitedAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[READ_CHUNK_BYTES];
        while (true)
        {
            var count = await stream.ReadAsync(chunk, cancellationToken);
            if (count == 0)
            {
                return buffer.ToArray();
            }

            if (buffer.Length + count > MAX_REQUEST_BYTES)
            {
                throw new IOException("OTLP request is too large.");
            }

            buffer.Write(chunk, 0, count);
        }
    }
}
