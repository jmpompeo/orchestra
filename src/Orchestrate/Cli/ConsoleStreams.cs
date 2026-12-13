using System.Text;

namespace Orchestrate.Cli;

// the writers for stdout and stderr. a terminal keeps the console's own Unicode writer; redirected output is
// always UTF-8 without a byte order mark, on every platform, and the console code page is never touched
public static class ConsoleStreams
{
    static readonly UTF8Encoding Utf8NoBom = new(false);

    public static TextWriter Output(bool redirected) => redirected ? Utf8Writer(Console.OpenStandardOutput()) : Console.Out;

    public static TextWriter Error(bool redirected) => redirected ? Utf8Writer(Console.OpenStandardError()) : Console.Error;

    public static StreamWriter Utf8Writer(Stream stream) => new(stream, Utf8NoBom) { AutoFlush = true };
}
