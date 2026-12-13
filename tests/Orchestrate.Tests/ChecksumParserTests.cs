using Orchestrate.Features.Update;
using Orchestrate.Shared;

namespace Orchestrate.Tests;

public class ChecksumParserTests
{
    [Test]
    public async Task Parser_reads_a_valid_manifest()
    {
        var sums = ChecksumParser.Parse(new string('a', 64) + "  orchestrate-osx-arm64.zip\n");

        await Check.That(sums["orchestrate-osx-arm64.zip"] == new string('a', 64), "checksum parser reads a valid manifest");
    }

    [Test]
    public async Task Parser_rejects_duplicate_entries()
    {
        var error = await Assert.That(() => ChecksumParser.Parse(new string('a', 64) + "  duplicate.zip\n" + new string('b', 64) + "  duplicate.zip\n")).Throws<OrchestrateException>();

        await Check.That(error!.Message.Contains("Duplicate SHA-256 manifest entry", StringComparison.Ordinal), "checksum parser rejects duplicate entries");
    }

    [Test]
    public async Task Parser_rejects_a_malformed_line()
    {
        var error = await Assert.That(() => ChecksumParser.Parse("not-a-hash  file.zip\n")).Throws<OrchestrateException>();

        await Assert.That(error!.Message).IsEqualTo("Invalid SHA-256 manifest entry: not-a-hash  file.zip");
    }
}
