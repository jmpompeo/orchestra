namespace Orchestrate.Tests.Heartbeat;

// pins the bytes the reflection-based legacy serializer wrote and the legacy argument errors.
// the fixtures were produced by the legacy orchestrate.exe (heartbeat status / bind --replace) from rich-before.js
public class HeartbeatLegacyParityTests
{
    static string Trim(string text) => text.TrimEnd('\r', '\n');

    static void SeedRichState(HeartbeatHarness hb)
    {
        Directory.CreateDirectory(hb.RunDir);
        File.WriteAllText(hb.StateFile, Repo.Fixture("rich-before.js"));
    }

    [Test]
    public async Task Status_prints_the_same_bytes_as_the_legacy_serializer()
    {
        using var hb = new HeartbeatHarness();
        SeedRichState(hb);

        var run = await hb.Hb("status", "--dir", hb.RunDir);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(Trim(run.Stdout)).IsEqualTo(Trim(Repo.Fixture("rich-status-before.json")));
    }

    [Test]
    public async Task Rewriting_a_state_file_gives_the_same_bytes_as_the_legacy_serializer()
    {
        using var hb = new HeartbeatHarness();
        SeedRichState(hb);

        var bind = await hb.Hb("bind", "--dir", hb.RunDir, "--session-id", "new-session", "--replace");
        var status = await hb.Hb("status", "--dir", hb.RunDir);

        await Assert.That(bind.ExitCode).IsEqualTo(0);
        await Assert.That(File.ReadAllText(hb.StateFile)).IsEqualTo(Repo.Fixture("rich-after-bind.js"));
        await Assert.That(Trim(status.Stdout)).IsEqualTo(Trim(Repo.Fixture("rich-status-after.json")));
    }

    [Test]
    [Arguments(new[] { "bogus" }, "Unknown heartbeat action 'bogus'.")]
    [Arguments(new[] { "bogus", "--dir", "x" }, "Unknown heartbeat action 'bogus'.")]
    [Arguments(new[] { "--dir", "x" }, "Unknown heartbeat action '--dir'.")]
    [Arguments(new[] { "status" }, "--dir is required.")]
    [Arguments(new[] { "status", "--dir", "x", "--dir", "y" }, "Duplicate --dir option.")]
    [Arguments(new[] { "bind", "--dir", "x", "--replace", "--replace", "--session-id", "a" }, "Duplicate --replace option.")]
    [Arguments(new[] { "status", "extra", "--dir", "x" }, "Unexpected argument 'extra'.")]
    [Arguments(new[] { "status", "--dir", "x", "--run-id", "r" }, "--run-id is not valid for heartbeat status.")]
    [Arguments(new[] { "init", "--dir", "x", "--task", "t" }, "--task is not valid for heartbeat init.")]
    [Arguments(new[] { "event", "--dir", "x", "--task", "t", "--status", "started", "--reason", "r", "--tokens-used", "4" }, "--tokens-used is not valid for heartbeat event.")]
    [Arguments(new[] { "init", "--dir=", "--run-id", "r" }, "--dir requires a value.")]
    [Arguments(new[] { "init", "--dir", "x" }, "--run-id is required.")]
    public async Task Argument_errors_keep_the_legacy_text(string[] args, string message)
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.RunAsync(args);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stdout).IsEmpty();
        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
    }

    [Test]
    [Arguments("window.ORCHESTRA_HEARTBEAT = {nope;", "Heartbeat file contains invalid JSON.")]
    [Arguments("hello", "Heartbeat file has an invalid format.")]
    [Arguments("window.ORCHESTRA_HEARTBEAT = {\"version\":2};", "Heartbeat file has invalid run metadata.")]
    [Arguments("window.ORCHESTRA_HEARTBEAT = null;", "Heartbeat file has invalid run metadata.")]
    public async Task A_corrupt_state_file_keeps_the_legacy_error(string content, string message)
    {
        using var hb = new HeartbeatHarness();
        Directory.CreateDirectory(hb.RunDir);
        File.WriteAllText(hb.StateFile, content);

        var run = await hb.Hb("status", "--dir", hb.RunDir);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
    }

    [Test]
    public async Task A_missing_run_says_it_was_not_initialized()
    {
        using var hb = new HeartbeatHarness();
        Directory.CreateDirectory(hb.RunDir);

        var run = await hb.Hb("status", "--dir", hb.RunDir);

        await Assert.That(run.Stderr).IsEqualTo("Error: Heartbeat run has not been initialized." + Environment.NewLine);
    }

    [Test]
    public async Task Bad_report_type_errors_name_the_legacy_types()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();
        var input = Path.Combine(hb.Root, "bad.json");

        File.WriteAllText(input, """{"outcome":12}""");
        var scalar = await hb.Hb("report", "--dir", hb.RunDir, "--file", input, "--source", "s");
        File.WriteAllText(input, """{"outcome":"a","tasks":[{"id":1}]}""");
        var nested = await hb.Hb("report", "--dir", hb.RunDir, "--file", input, "--source", "s");

        await Assert.That(scalar.Stderr).IsEqualTo("Error: Invalid snapshot JSON: The JSON value could not be converted to System.String. Path: $.outcome | LineNumber: 0 | BytePositionInLine: 13." + Environment.NewLine);
        await Assert.That(nested.Stderr).IsEqualTo("Error: Invalid snapshot JSON: The JSON value could not be converted to System.String. Path: $.tasks[0].id | LineNumber: 0 | BytePositionInLine: 31." + Environment.NewLine);
    }
}
