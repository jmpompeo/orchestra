using System.Text.Json;
using Orchestrate.Shared.Json;
using Orchestrate.Shared.Ownership;

namespace Orchestrate.Tests;

// state.json is read by the previous release too, so the source-generated writer has to match the
// reflection-based one the previous release used: names, indentation and escaping
public class StateJsonTests
{
    static readonly JsonSerializerOptions Previous = new() { WriteIndented = true };

    static StateDocument Document() => new(1, new Dictionary<string, string>
    {
        [@"C:\Users\me\.codex\AGENTS.md"] = new string('a', 64),
        ["/home/me/.claude/skills/caf\u00e9/SKILL.md"] = new string('b', 64),
        ["/home/me/a+b & <c> 'd' \"e\".md"] = new string('c', 64),
        ["/home/me/emoji-\U0001F600.md"] = new string('d', 64),
    });

    [Test]
    public async Task The_source_generated_writer_matches_the_reflection_writer_byte_for_byte()
    {
        var state = Document();

        var generated = JsonSerializer.Serialize(state, OrchestrateJson.Default.StateDocument);

        await Assert.That(generated).IsEqualTo(JsonSerializer.Serialize(state, Previous));
    }

    [Test]
    public async Task An_empty_document_matches_too()
    {
        var generated = JsonSerializer.Serialize(StateDocument.Empty(), OrchestrateJson.Default.StateDocument);

        await Assert.That(generated).IsEqualTo(JsonSerializer.Serialize(StateDocument.Empty(), Previous));
    }

    [Test]
    public async Task The_file_on_disk_is_the_same_text_without_a_trailing_newline()
    {
        using var sandbox = Sandbox.Create();
        var store = new StateStore(sandbox.StatePath);

        store.Save(Document());

        await Assert.That(File.ReadAllText(sandbox.StatePath)).IsEqualTo(JsonSerializer.Serialize(Document(), Previous));
        await Assert.That(File.ReadAllBytes(sandbox.StatePath).AsSpan().StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf])).IsFalse();
    }

    [Test]
    public async Task Property_names_stay_pascal_case()
    {
        var generated = JsonSerializer.Serialize(Document(), OrchestrateJson.Default.StateDocument);

        await Assert.That(generated).Contains("\"Version\": 1");
        await Assert.That(generated).Contains("\"Files\": {");
    }

    [Test]
    public async Task Compact_json_from_the_previous_release_loads()
    {
        using var sandbox = Sandbox.Create();
        Directory.CreateDirectory(sandbox.State);
        File.WriteAllText(sandbox.StatePath, JsonSerializer.Serialize(Document()));

        var loaded = new StateStore(sandbox.StatePath).Load();

        await Assert.That(loaded.Files.Count).IsEqualTo(4);
        await Assert.That(loaded.Files["/home/me/a+b & <c> 'd' \"e\".md"]).IsEqualTo(new string('c', 64));
    }

    [Test]
    public async Task Invalid_json_is_reported_with_the_state_path()
    {
        using var sandbox = Sandbox.Create();
        Directory.CreateDirectory(sandbox.State);
        File.WriteAllText(sandbox.StatePath, "not json");

        var run = await sandbox.RunAsync("status");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr).IsEqualTo($"Error: State file is invalid JSON: {sandbox.StatePath}. Move it aside after reviewing it; configuration was not changed." + Environment.NewLine);
    }
}
