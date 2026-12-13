---
name: orchestrate
description: Use when you need to install, update, inspect or remove the Orchestra agent workflow (skills, subagent definitions, shared policy) for Codex, Claude Code or Cursor, create a project's agent files, compare model assignments, or track a long-running agent run, using the orchestrate command-line tool.
---

# orchestrate

The CLI behind Orchestra, a portable AI engineering workflow. It writes skills, subagent definitions and a shared policy into a user's home directory or a project, and records what it wrote so it never overwrites a file the user changed. Output is plain text. Every failure is one line on stderr, `Error: <message>`, with exit code 2.

Install and init commands take `--tools` (`codex`, `claude`, `cursor`, comma-separated, or `all`). Always pass it: without a terminal the command exits 2 instead of asking. Preview with `--dry-run` (install, uninstall) or without `--apply` (init-project) before changing anything. A command takes only the flags listed for it below; any other is `Unknown option '<flag>'.` (exit 2). `--help` or `-h` anywhere on the line prints that command's help (for `heartbeat`, unless it is the value of an option such as `--reason -h`).

## Commands

- `orchestrate install --tools codex,claude [--dry-run] [--backup]` writes `~/.codex`, `~/.agents/skills` and `~/.claude`. Each file prints one line: `CREATE`, `UPDATE`, `UNCHANGED`, `CONFLICT`, `APPEND` or `BACKUP`/`REPLACE`. A file you changed is a `CONFLICT` and stays untouched unless you pass `--backup`, which keeps your copy as `<file>.backup.<timestamp>`. An existing `CLAUDE.md` or `AGENTS.md` keeps its text and gains one block between `<!-- orchestra:begin -->` and `<!-- orchestra:end -->`. The last line is `Install complete: N file change(s)`.
- `orchestrate uninstall --tools codex,claude [--dry-run]` removes only files that still match what install wrote (`REMOVE`) and leaves changed ones (`PRESERVE`). Only the managed block is cut from `CLAUDE.md` and `AGENTS.md`. `--tools` is required and cursor is refused.
- `orchestrate status` prints the state file path and how many files are tracked for Codex and Claude.
- `orchestrate doctor` prints the home and state paths and the bundled skills. Home comes from `AGENT_HARNESS_HOME`, the state file from `AGENT_HARNESS_STATE_HOME`; set both to a scratch folder to try things safely.
- `orchestrate init-project --tools claude [--apply]` previews (`CREATE` or `CONFLICT` per file), and with `--apply` creates the missing agent files in the current directory: `docs/`, `AGENTS.md`, `CLAUDE.md`, `.cursor/`. An existing file is a `CONFLICT` and is never edited. Run it from the project root.
- `orchestrate cursor-rules --print` prints the rules to paste into Cursor's user rules. `--print` is required.
- `orchestrate update [--dry-run]` downloads the latest release anonymously, checks its SHA-256 and replaces the executable. It never changes configuration, so run `install --dry-run` afterwards.
- `orchestrate models inspect --tool codex|claude [--evidence FILE]` compares the bundled model assignments with the installed agent files, and lists evidence you supply under each role (unverified). `orchestrate models candidate --config FILE [--tool codex|claude] [--results FILE]` checks a proposed `models.conf`. Both are read-only.
- `orchestrate heartbeat <verb> --dir PATH [options]` keeps a long-running run observable. Verbs: `init` creates the run and its dashboard, `event` records a task as started, finished, blocked or failed, `report` stores a progress snapshot, `dashboard` refreshes the dashboard page, `usage` records an absolute token total, `collect-codex` and `collect-claude` read native usage, `bind` ties the run to a session, `hook` takes hook JSON on stdin, `status` prints a JSON summary. Run `orchestrate help heartbeat` for the flags of each verb.
- `orchestrate help [command]` is the same as `orchestrate <command> --help`: flags, examples and exit codes.
- `orchestrate skill` prints this file.
- `orchestrate --version` prints the version and the runtime id.

## Exit codes

| code | meaning |
|---|---|
| 0 | success, including a preview and a `CONFLICT` that was left alone |
| 2 | bad usage or any failure; stderr is `Error: <message>` |

A `CONFLICT` line is not an error. It means the file was kept as it is. Read the lines, then decide whether to merge by hand or pass `--backup`.

## Examples

```sh
orchestrate install --tools claude --dry-run
orchestrate install --tools codex,claude
orchestrate init-project --tools claude --apply
orchestrate uninstall --tools claude --dry-run
orchestrate models inspect --tool claude
orchestrate skill > ~/.claude/skills/orchestrate/SKILL.md
```
