using System.Text;
using Orchestrate.Cli;

namespace Orchestrate.Tests;

public class ConsoleStreamsTests
{
    const string NON_ASCII = "é日本";

    [Test]
    public async Task The_redirected_writer_writes_utf8_with_no_byte_order_mark()
    {
        using var stream = new MemoryStream();
        using var writer = ConsoleStreams.Utf8Writer(stream);

        writer.Write(NON_ASCII);

        await Assert.That(stream.ToArray()).IsEquivalentTo(new UTF8Encoding(false).GetBytes(NON_ASCII));
    }

    [Test]
    public async Task The_redirected_writer_has_flushed_by_the_time_a_write_returns()
    {
        using var stream = new MemoryStream();
        using var writer = ConsoleStreams.Utf8Writer(stream);

        writer.WriteLine("one");
        var afterFirst = stream.Length;
        writer.Write("two");

        await Assert.That(afterFirst).IsEqualTo(("one" + Environment.NewLine).Length);
        await Assert.That(stream.Length).IsEqualTo(afterFirst + 3);
    }

    [Test]
    public async Task The_redirected_writer_uses_the_platform_line_ending()
    {
        using var stream = new MemoryStream();
        using var writer = ConsoleStreams.Utf8Writer(stream);

        writer.WriteLine("x");

        await Assert.That(Encoding.UTF8.GetString(stream.ToArray())).IsEqualTo("x" + Environment.NewLine);
    }
}
