namespace Orchestrate.Parity;

// mergeable instruction files (CLAUDE.md, AGENTS.md): append, update, unchanged, malformed, and removal
public static class MergeScenarios
{
    public static IEnumerable<Scenario> Get()
    {
        var shapes = new (string Name, Action<Sandbox, string> Seed)[]
        {
            ("lf-trailing-newline", (sb, rel) => sb.Write(rel, "my rules\n")),
            ("lf-no-trailing-newline", (sb, rel) => sb.Write(rel, "my rules")),
            ("crlf", (sb, rel) => sb.Write(rel, "my rules\r\nsecond line\r\n")),
            ("crlf-no-trailing-newline", (sb, rel) => sb.Write(rel, "my rules\r\nsecond line")),
            ("bom", (sb, rel) => sb.WriteBom(rel, "my rules\n")),
            ("bom-crlf", (sb, rel) => sb.WriteBom(rel, "my rules\r\n")),
            ("empty-file", (sb, rel) => sb.Write(rel, "")),
            ("blank-line-only", (sb, rel) => sb.Write(rel, "\n")),
            ("two-trailing-newlines", (sb, rel) => sb.Write(rel, "my rules\n\n"))
        };
        foreach (var (name, seed) in shapes)
        {
            // append, rerun unchanged, then remove again: the user's bytes must come back
            yield return ScenarioBuilder.New("merge/claude-roundtrip-" + name)
                .Seed(sb => seed(sb, Fx.CLAUDE_MD))
                .Run(Fx.Install("claude"))
                .Run(Fx.Install("claude"))
                .Run(Fx.Uninstall("claude"));
        }
        yield return ScenarioBuilder.New("merge/codex-roundtrip-lf")
            .Seed(sb => sb.Write(Fx.CODEX_MD, "my codex rules\n"))
            .Run(Fx.Install("codex"))
            .Run(Fx.Uninstall("codex"));
        yield return ScenarioBuilder.New("merge/codex-append-crlf")
            .Seed(sb => sb.Write(Fx.CODEX_MD, "my codex rules\r\n"))
            .Run(Fx.Install("codex"));
        yield return ScenarioBuilder.New("merge/both-tools-existing-files")
            .Seed(sb =>
            {
                sb.Write(Fx.CLAUDE_MD, "claude mine\n");
                sb.Write(Fx.CODEX_MD, "codex mine\n");
            })
            .Run(Fx.Install("all"))
            .Run(Fx.Uninstall("claude,codex"));
        yield return ScenarioBuilder.New("merge/dry-run-append")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "my rules\n"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("merge/dry-run-update")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "my rules\n"))
            .Run(Fx.Install("claude"))
            .Do("make the block stale", sb => Fx.ReplaceBlockBody(sb, Fx.CLAUDE_MD, "stale body"))
            .Run(Fx.Install("claude", "--dry-run"));
        yield return ScenarioBuilder.New("merge/update-present-block-lf")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "before\n"))
            .Run(Fx.Install("claude"))
            .Do("make the block stale", sb => Fx.ReplaceBlockBody(sb, Fx.CLAUDE_MD, "stale body"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("merge/update-present-block-crlf")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "before\r\n"))
            .Run(Fx.Install("claude"))
            .Do("make the block stale", sb => Fx.ReplaceBlockBody(sb, Fx.CLAUDE_MD, "stale body"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("merge/update-block-with-text-after")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "before\n"))
            .Run(Fx.Install("claude"))
            .Do("user adds text after the block", sb => sb.Append(Fx.CLAUDE_MD, "\nafter the block\n"))
            .Do("make the block stale", sb => Fx.ReplaceBlockBody(sb, Fx.CLAUDE_MD, "stale body"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/legacy-block-without-metadata-updated")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "before\n\n" + Fx.LEGACY_BLOCK + "\n\nafter\n"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/legacy-block-crlf")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "before\r\n\r\n" + Fx.LEGACY_BLOCK.Replace("\n", "\r\n") + "\r\n"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("merge/legacy-block-only-file-deleted-on-uninstall")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, Fx.LEGACY_BLOCK))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/legacy-block-only-file-with-bom-kept")
            .Seed(sb => sb.WriteBom(Fx.CLAUDE_MD, Fx.LEGACY_BLOCK + "\n"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/legacy-block-with-text-before-uninstall")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "before\n\n" + Fx.LEGACY_BLOCK + "\n"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/legacy-block-dry-run-uninstall")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, Fx.LEGACY_BLOCK))
            .Run(Fx.Uninstall("claude", "--dry-run"));

        var malformed = new (string Name, string Text)[]
        {
            ("two-begins", Fx.BEGIN + "\na\n" + Fx.END + "\n" + Fx.BEGIN + "\nb\n" + Fx.END + "\n"),
            ("two-begins-one-end", Fx.BEGIN + "\na\n" + Fx.BEGIN + "\nb\n" + Fx.END + "\n"),
            ("end-before-begin", Fx.END + "\nmid\n" + Fx.BEGIN + "\n"),
            ("only-begin", "text\n" + Fx.BEGIN + "\nunterminated\n"),
            ("only-end", "text\n" + Fx.END + "\n")
        };
        foreach (var (name, text) in malformed)
        {
            yield return ScenarioBuilder.New("merge/malformed-" + name)
                .Seed(sb => sb.Write(Fx.CLAUDE_MD, text))
                .Run(Fx.Install("claude"))
                .Run(Fx.Uninstall("claude"));
        }
        yield return ScenarioBuilder.New("merge/inline-marker-mention-is-ignored")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "see " + Fx.BEGIN + " inline and " + Fx.END + " too\n"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/marker-with-trailing-space-is-ignored")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, Fx.BEGIN + " \nbody\n" + Fx.END + " \n"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("merge/marker-with-cr-only-lines-count")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "a\r\n" + Fx.BEGIN + "\r\nold\r\n" + Fx.END + "\r\n"))
            .Run(Fx.Install("claude"));
        yield return ScenarioBuilder.New("merge/invalid-utf8-conflict")
            .Seed(sb => sb.WriteBytes(Fx.CLAUDE_MD, [0x61, 0xFF, 0xFE, 0x62]))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/backup-flag-replaces-user-file")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "my rules\n"))
            .Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("merge/tracked-file-modified-conflicts")
            .Run(Fx.Install("claude"))
            .Do("user appends to the tracked file", sb => sb.Append(Fx.CLAUDE_MD, "\nmine\n"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/tracked-file-holding-a-block-is-preserved-not-stripped")
            .Seed(sb =>
            {
                sb.Write(Fx.CLAUDE_MD, "mine\n\n" + Fx.LEGACY_BLOCK + "\n");
                sb.WriteState((Fx.CLAUDE_MD, new string('a', 64)));
            })
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/tracked-file-modified-backup")
            .Run(Fx.Install("claude"))
            .Do("user appends to the tracked file", sb => sb.Append(Fx.CLAUDE_MD, "\nmine\n"))
            .Run(Fx.Install("claude", "--backup"));
        yield return ScenarioBuilder.New("merge/fresh-install-creates-whole-file-then-uninstall-removes-it")
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/uninstall-keeps-block-of-unselected-tool")
            .Seed(sb =>
            {
                sb.Write(Fx.CLAUDE_MD, "claude mine\n");
                sb.Write(Fx.CODEX_MD, "codex mine\n");
            })
            .Run(Fx.Install("all"))
            .Run(Fx.Uninstall("codex"));
        yield return ScenarioBuilder.New("merge/uninstall-dry-run-keeps-block")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "mine\n"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude", "--dry-run"));
        yield return ScenarioBuilder.New("merge/uninstall-twice-after-merge")
            .Seed(sb => sb.Write(Fx.CLAUDE_MD, "mine\n"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/directory-at-instruction-file")
            .Seed(sb => sb.Mkdir(Fx.CLAUDE_MD))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
        yield return ScenarioBuilder.New("merge/junction-at-instruction-file")
            .Seed(sb => sb.Junction(Fx.CLAUDE_MD, "home/elsewhere"))
            .Run(Fx.Install("claude"))
            .Run(Fx.Uninstall("claude"));
    }
}
