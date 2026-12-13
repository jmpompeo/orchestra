namespace Orchestrate.Tests.Heartbeat;

// every message here was printed by the legacy orchestrate.exe for the same words (heartbeat <args>, exit 2).
// the parser used to answer these four shapes with its own text; the route now checks them itself
public class HeartbeatMalformedArgsTests
{
    const string DIR = "<dir>";

    static async Task AssertLegacyError(string[] args, string message)
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.RunAsync([.. args.Select(a => a.Replace(DIR, hb.RunDir))]);

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stdout).IsEmpty();
        await Assert.That(run.Stderr).IsEqualTo($"Error: {message}{Environment.NewLine}");
        await Assert.That(Directory.Exists(hb.RunDir)).IsFalse();
    }

    [Test]
    [Arguments(new[] { "init", "--dir", DIR, "--run-id" }, "--run-id requires a value.")]
    [Arguments(new[] { "status", "--dir" }, "--dir requires a value.")]
    [Arguments(new[] { "event", "--dir", DIR, "--reason" }, "--reason requires a value.")]
    public async Task A_value_flag_in_last_position_asks_for_its_value(string[] args, string message) =>
        await AssertLegacyError(args, message);

    [Test]
    [Arguments(new[] { "init", "--dir", DIR, "--bogus", "1" }, "--bogus is not valid for heartbeat init.")]
    [Arguments(new[] { "status", "--dir", DIR, "--json", "1" }, "--json is not valid for heartbeat status.")]
    [Arguments(new[] { "init", "--json" }, "--json requires a value.")]
    [Arguments(new[] { "init", "--bogus" }, "--bogus requires a value.")]
    [Arguments(new[] { "init", "-x" }, "Unexpected argument '-x'.")]
    [Arguments(new[] { "init", "--" }, "Unexpected argument '--'.")]
    [Arguments(new[] { "--bogus" }, "Unknown heartbeat action '--bogus'.")]
    [Arguments(new[] { "-x" }, "Unknown heartbeat action '-x'.")]
    public async Task An_unknown_flag_gets_the_legacy_message(string[] args, string message) =>
        await AssertLegacyError(args, message);

    [Test]
    [Arguments(new[] { "init", "--dir", DIR, "--k", "--v" }, "--k requires a value.")]
    [Arguments(new[] { "bind", "--dir", DIR, "--session-id", "a", "--replace=x" }, "--replace takes no value.")]
    [Arguments(new[] { "bind", "--dir", DIR, "--replace=" }, "--replace takes no value.")]
    [Arguments(new[] { "init", "--dir=", "--run-id", "r" }, "--dir requires a value.")]
    [Arguments(new[] { "init", "--dir", DIR, "--run-id=" }, "--run-id requires a value.")]
    public async Task A_flag_followed_by_a_flag_or_an_attached_replace_value_is_refused(string[] args, string message) =>
        await AssertLegacyError(args, message);

    [Test]
    [Arguments(new[] { "--dir", DIR, "init" }, "Unknown heartbeat action '--dir'.")]
    [Arguments(new[] { "--dir=x", "status" }, "Unknown heartbeat action '--dir=x'.")]
    [Arguments(new[] { "--replace", "bind" }, "Unknown heartbeat action '--replace'.")]
    public async Task A_flag_where_the_verb_belongs_is_an_unknown_action(string[] args, string message) =>
        await AssertLegacyError(args, message);

    [Test]
    public async Task An_unknown_verb_with_help_after_it_stays_the_legacy_error()
    {
        await AssertLegacyError(["bogus", "--help"], "Unknown heartbeat action 'bogus'.");
    }

    [Test]
    public async Task Help_before_the_verb_is_the_overview_whatever_follows()
    {
        using var hb = new HeartbeatHarness();

        var run = await hb.Hb("--help", "init");
        var overview = await hb.Hb("--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).IsEqualTo(overview.Stdout);
    }

    [Test]
    [Arguments("--help")]
    [Arguments("-h")]
    public async Task Help_anywhere_after_a_valid_verb_is_that_verbs_help(string help)
    {
        using var hb = new HeartbeatHarness();

        var plain = await hb.Hb("event", "--help");
        var run = await hb.Hb("event", "--dir", hb.RunDir, "--task", "t", help);

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).IsEqualTo(plain.Stdout);
        await Assert.That(Directory.Exists(hb.RunDir)).IsFalse();
    }

    [Test]
    public async Task A_dash_h_that_is_a_flags_value_is_not_help()
    {
        using var hb = new HeartbeatHarness();
        await hb.InitAsync();

        var run = await hb.Hb("event", "--dir", hb.RunDir, "--task", "t", "--status", "started", "--reason", "-h");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(File.ReadAllText(hb.StateFile)).Contains("\"reason\":\"-h\"");
    }
}
