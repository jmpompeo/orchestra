using System.IO.Compression;
using Orchestrate.Shared;
using Orchestrate.Shared.Files;

namespace Orchestrate.Features.Update;

public sealed record UpdateOptions(bool DryRun);

// replaces this executable with the latest public release after checking its SHA-256. never touches configuration.
// httpClient, processPath, runtimeId and replaceSelf are injected so a test can run it without a network or a real exe
public sealed class UpdateCommand(
    RunContext run,
    HttpClient? httpClient = null,
    string? processPath = null,
    string? runtimeId = null,
    Action<string, string>? replaceSelf = null)
{
    const string REPOSITORY = "jmpompeo/orchestra";
    const string LATEST_RELEASE_BASE_URL = $"https://github.com/{REPOSITORY}/releases/latest/download/";
    const string CHECKSUM_ASSET = "SHA256SUMS";

    static readonly HttpClient DefaultHttpClient = new() { Timeout = TimeSpan.FromMinutes(5) };

    readonly HttpClient _http = httpClient ?? DefaultHttpClient;
    readonly Action<string, string> _replaceSelf = replaceSelf ?? SelfReplacer.Replace;

    public async Task<ExitCode> RunAsync(UpdateOptions options, CancellationToken ct)
    {
        var output = run.Env.Out;
        var rid = runtimeId ?? RuntimeIds.Current();
        if (options.DryRun)
        {
            output.WriteLine($"DRY-RUN: would anonymously download the latest stable public release for {rid}, verify SHA256SUMS, and replace this executable.");
            return ExitCode.Success;
        }

        var self = processPath ?? run.Env.ProcessPath ?? throw OrchestrateException.Usage("Could not determine the running executable path.");
        var zipName = $"orchestrate-{rid}.zip";
        var temp = Path.Combine(Path.GetTempPath(), "orchestrate-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            var zip = Path.Combine(temp, zipName);
            var manifest = Path.Combine(temp, CHECKSUM_ASSET);
            await DownloadReleaseAssetAsync(zipName, zip, ct);
            await DownloadReleaseAssetAsync(CHECKSUM_ASSET, manifest, ct);
            var checksums = ChecksumParser.Parse(File.ReadAllText(manifest));
            if (!checksums.TryGetValue(zipName, out var expected))
            {
                throw OrchestrateException.Usage($"SHA256SUMS does not contain {zipName}.");
            }

            if (!string.Equals(FileHash.OfFile(zip), expected, StringComparison.OrdinalIgnoreCase))
            {
                throw OrchestrateException.Usage("Downloaded release checksum did not match SHA256SUMS; executable was not replaced.");
            }

            ZipFile.ExtractToDirectory(zip, temp, overwriteFiles: true);
            var candidate = Path.Combine(temp, OperatingSystem.IsWindows() ? "orchestrate.exe" : "orchestrate");
            if (!File.Exists(candidate))
            {
                throw OrchestrateException.Usage("Release archive did not contain the expected executable.");
            }

            _replaceSelf(candidate, self);
            output.WriteLine("Updated the CLI binary. Run 'orchestrate install --tools ... --dry-run' to preview configuration changes; update never changes configuration automatically.");
        }
        finally
        {
            try
            {
                Directory.Delete(temp, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // a locked temp folder is left for the OS to clean up
            }
        }
        return ExitCode.Success;
    }

    async Task DownloadReleaseAssetAsync(string assetName, string destination, CancellationToken ct)
    {
        var uri = new Uri(LATEST_RELEASE_BASE_URL + Uri.EscapeDataString(assetName));
        try
        {
            using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode)
            {
                throw OrchestrateException.Usage($"Could not download {assetName} from {uri} (HTTP {(int)response.StatusCode}). Download the release manually from https://github.com/{REPOSITORY}/releases/latest and retry.");
            }

            await using var source = await response.Content.ReadAsStreamAsync(ct);
            await using var file = File.Create(destination);
            await source.CopyToAsync(file, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException && !ct.IsCancellationRequested)
        {
            throw OrchestrateException.Usage($"Could not download {assetName} from {uri}: {ex.Message} Download the release manually from https://github.com/{REPOSITORY}/releases/latest and retry.");
        }
    }
}
