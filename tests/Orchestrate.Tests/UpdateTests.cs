using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Orchestrate.Features.Update;
using Orchestrate.Shared;

namespace Orchestrate.Tests;

public class UpdateTests
{
    const string RID = "test-rid";
    const string ZIP_NAME = "orchestrate-test-rid.zip";

    static readonly byte[] ReleaseBinary = "updated orchestra"u8.ToArray();

    static byte[] ReleaseZip(string executableName, byte[] contents)
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(executableName);
            using var stream = entry.Open();
            stream.Write(contents);
        }
        return memory.ToArray();
    }

    static byte[] Zip() => ReleaseZip(OperatingSystem.IsWindows() ? "orchestrate.exe" : "orchestrate", ReleaseBinary);

    static string HashOf(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    static StubHttpHandler Handler(string sums) => new(new Dictionary<string, byte[]>
    {
        [ZIP_NAME] = Zip(),
        ["SHA256SUMS"] = Encoding.UTF8.GetBytes(sums),
    });

    static async Task<(string Output, string Self)> RunAsync(Sandbox sandbox, StubHttpHandler handler, Action<string, string> replace)
    {
        using var output = new StringWriter();
        var self = Path.Combine(sandbox.Root, "orchestrate-current");
        Directory.CreateDirectory(sandbox.Root);
        File.WriteAllText(self, "current orchestra");
        var run = new RunContext(sandbox.Env() with { Out = output });
        var command = new UpdateCommand(run, new HttpClient(handler), self, RID, replace);

        await command.RunAsync(new UpdateOptions(DryRun: false), CancellationToken.None);

        return (output.ToString(), self);
    }

    [Test]
    public async Task Dry_run_describes_an_anonymous_stable_release_download()
    {
        using var sandbox = Sandbox.Create();
        using var output = new StringWriter();
        var command = new UpdateCommand(new RunContext(sandbox.Env() with { Out = output }), runtimeId: RID);

        var exit = await command.RunAsync(new UpdateOptions(DryRun: true), CancellationToken.None);

        await Check.That(exit == ExitCode.Success && output.ToString().Contains("latest stable public release", StringComparison.Ordinal), "update dry-run describes anonymous stable release download");
        await Assert.That(output.ToString()).IsEqualTo($"DRY-RUN: would anonymously download the latest stable public release for {RID}, verify SHA256SUMS, and replace this executable." + Environment.NewLine);
    }

    [Test]
    public async Task Update_verifies_and_stages_the_public_release_executable()
    {
        using var sandbox = Sandbox.Create();
        var handler = Handler($"{HashOf(Zip())}  {ZIP_NAME}\n");
        byte[]? contents = null;
        string? target = null;

        var (output, self) = await RunAsync(sandbox, handler, (candidate, to) =>
        {
            contents = File.ReadAllBytes(candidate);
            target = to;
        });

        await Check.That(contents!.SequenceEqual(ReleaseBinary) && target == self, "update verifies and stages the public release executable");
        await Check.That(handler.RequestedAssets.SequenceEqual([ZIP_NAME, "SHA256SUMS"]), "update requests only stable public release assets");
        await Check.That(handler.RequestedUris.All(x => x.StartsWith("https://github.com/jmpompeo/orchestra/releases/latest/download/", StringComparison.OrdinalIgnoreCase)), "update uses stable anonymous release URLs");
        await Assert.That(output).IsEqualTo("Updated the CLI binary. Run 'orchestrate install --tools ... --dry-run' to preview configuration changes; update never changes configuration automatically." + Environment.NewLine);
    }

    [Test]
    public async Task A_checksum_mismatch_never_replaces_the_executable()
    {
        using var sandbox = Sandbox.Create();
        var replaced = false;

        var error = await Assert.That(() => RunAsync(sandbox, Handler($"{new string('0', 64)}  {ZIP_NAME}\n"), (_, _) => replaced = true)).Throws<OrchestrateException>();

        await Check.That(error!.Message.Contains("checksum did not match", StringComparison.Ordinal) && !replaced, "checksum mismatch never replaces the executable");
        await Assert.That(error.ExitCode).IsEqualTo(ExitCode.Usage);
    }

    [Test]
    public async Task A_missing_checksum_entry_never_replaces_the_executable()
    {
        using var sandbox = Sandbox.Create();
        var replaced = false;

        var error = await Assert.That(() => RunAsync(sandbox, Handler($"{HashOf(Zip())}  another-platform.zip\n"), (_, _) => replaced = true)).Throws<OrchestrateException>();

        await Check.That(error!.Message.Contains($"does not contain {ZIP_NAME}", StringComparison.Ordinal) && !replaced, "missing checksum entry never replaces the executable");
    }

    [Test]
    public async Task A_duplicate_checksum_entry_never_replaces_the_executable()
    {
        using var sandbox = Sandbox.Create();
        var replaced = false;
        var line = $"{HashOf(Zip())}  {ZIP_NAME}\n";

        var error = await Assert.That(() => RunAsync(sandbox, Handler(line + line), (_, _) => replaced = true)).Throws<OrchestrateException>();

        await Check.That(error!.Message.Contains("Duplicate SHA-256 manifest entry", StringComparison.Ordinal) && !replaced, "duplicate checksum entry never replaces the executable");
    }

    [Test]
    public async Task A_failed_download_explains_how_to_download_by_hand()
    {
        using var sandbox = Sandbox.Create();

        var error = await Assert.That(() => RunAsync(sandbox, new StubHttpHandler(new Dictionary<string, byte[]>()), (_, _) => throw new InvalidOperationException("must not replace"))).Throws<OrchestrateException>();

        await Check.That(error!.Message.Contains("Download the release manually", StringComparison.Ordinal), "download failure provides corrective instructions");
        await Assert.That(error.Message).Contains("(HTTP 404)");
    }

    [Test]
    public async Task Update_removes_its_temp_folder_when_it_is_done()
    {
        using var sandbox = Sandbox.Create();
        string? staged = null;

        await RunAsync(sandbox, Handler($"{HashOf(Zip())}  {ZIP_NAME}\n"), (candidate, _) => staged = Path.GetDirectoryName(candidate));

        await Assert.That(staged).IsNotNull();
        await Assert.That(Directory.Exists(staged)).IsFalse();
    }

    sealed class StubHttpHandler(IReadOnlyDictionary<string, byte[]> assets) : HttpMessageHandler
    {
        public List<string> RequestedAssets { get; } = [];

        public List<string> RequestedUris { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var asset = Path.GetFileName(request.RequestUri?.AbsolutePath) ?? "";
            RequestedAssets.Add(asset);
            RequestedUris.Add(request.RequestUri?.AbsoluteUri ?? "");
            if (!assets.TryGetValue(asset, out var contents))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(contents) });
        }
    }
}
