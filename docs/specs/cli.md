# CLI spec

Reference for every `orchestrate` command except `heartbeat`, which has its own section when its port lands. Behavior described here is the contract the tests check. When behavior and spec disagree, fix one of them in the same change.

Apart from the help text, `--version`, `orchestrate skill` and the eight corrections listed in [decisions.md](../decisions.md) (`prompt-typo`, `summary-space`, `unknown-command`, `help-anywhere`, `strict-flags`, `tools-value`, `empty-env`, `utf8-output`), what a command prints and writes is what the previous release printed and wrote: same stdout, same stderr, same exit code, same files. The sections below mark the parts that look odd but are kept on purpose.

## Commands

| command | does |
|---|---|
| `orchestrate install [--tools T] [--dry-run] [--backup]` | Write the Orchestra skills, subagent definitions and shared policy into the home directory for Codex and Claude Code, and record what was written. |
| `orchestrate uninstall --tools T [--dry-run]` | Remove the files install wrote and the user has not changed. |
| `orchestrate status` | Print the state file path and how many files are tracked per tool. |
| `orchestrate doctor` | Print the home and state paths and the bundled skills. |
| `orchestrate init-project [--tools T] [--apply]` | Preview, or with `--apply` create, the agent files in the current directory. |
| `orchestrate cursor-rules --print` | Print the rules to paste into Cursor's user rules. |
| `orchestrate update [--dry-run]` | Replace this executable with the latest GitHub release. |
| `orchestrate models inspect --tool T [--evidence FILE]` | Compare bundled model assignments with installed agents and supplied evidence. Read-only. |
| `orchestrate models candidate --config FILE [--tool T] [--results FILE]` | Check a proposed `models.conf`. Read-only. |
| `orchestrate heartbeat <verb> ...` | Track a long-running agent run. |
| `orchestrate skill` | Print the agent skill (`src/Orchestrate/Skill/SKILL.md`, embedded in the exe) to stdout. |
| `orchestrate help [command]` | The same text as `orchestrate <command> --help`. |

`T` is a comma-separated list of `codex`, `claude`, `cursor`, or `all`. Command names are case-insensitive (`INSTALL` works) except `help`.

## Flags

| flag | commands | meaning |
|---|---|---|
| `--tools T` or `--tools=T` | install, uninstall, init-project | Which tools. install and init-project ask on a terminal when it is missing. Without a terminal that is exit 2. uninstall requires it. |
| `--dry-run` | install, uninstall, update | Print what would happen and change nothing. |
| `--backup` | install | Replace a file the user changed, after moving it to `<file>.backup.<yyyyMMddHHmmss>` (a numeric suffix if that name exists). |
| `--apply` | init-project | Create the files. Without it the command only previews. |
| `--print` | cursor-rules | Required. |
| `--tool T` | models inspect, models candidate | `codex` or `claude`. Required for inspect. |
| `--evidence FILE` | models inspect | JSON of observations, see below. |
| `--config FILE` | models candidate | Required. The proposed `models.conf`. |
| `--results FILE` | models candidate | An evaluate-efficiency v1 report to print next to the check. |
| `--help`, `-h` | all | One screen: usage, flags, notes, examples and the exit codes. |
| `--version` | root | Print the version and the runtime identifier: `2.11.0 (win-x64)`. The first word is the version. |

### How arguments are read

This is hand-written, not the generic parser, so the errors stay the ones scripts already handle.

- A command name is matched case-insensitively (`INSTALL` works), except `help`, which only works in lowercase. An unknown name is reported first, before any flag is looked at: `orchestrate nope --bad` is `Unknown command 'nope'. Run orchestrate --help.` The name is echoed as typed. When a command (any of the table above, `models`, `heartbeat` or `help`) is within two edits of it, the message is `Unknown command 'instal'. Did you mean 'install'? Run orchestrate --help.` After an unknown command, `--help` or `-h` as the very next argument still prints the root help, exit 0.
- A config command accepts only the flags it reads. Anything else, including a stray word, is `Unknown option '<arg>'.`, exit 2, and the first one met is the one reported. `--tools=` is the same flag as `--tools`.

  | command | flags |
  |---|---|
  | install | `--tools`, `--dry-run`, `--backup` |
  | uninstall | `--tools`, `--dry-run` |
  | init-project | `--tools`, `--apply` |
  | cursor-rules | `--print` |
  | update | `--dry-run` |
  | status, doctor, skill | none |

- `--tools` takes the next argument, which may not start with `-`: `--tools --dry-run` is `--tools requires a value.` (`--tools=--dry-run` is the tool `--dry-run`, which is unknown). A repeated `--tools` keeps the last one. `--tools=` and `--tools ""` are an empty list: `At least one tool is required.`.
- `--help` or `-h` anywhere after a config command, or after `models inspect` or `models candidate`, prints that command's help and exits 0, whatever else is on the line (a bad flag, a bad or missing value, a flag the command does not take, `--tool -h`). Under `heartbeat <verb>` a help word anywhere that is not the value of an option does the same (`heartbeat status --dir run -h`); a value that happens to be `-h` (`--reason -h`) stays a value there. `heartbeat` with an unknown verb stays `Unknown heartbeat action '<verb>'.`, and `models` with an unknown subcommand stays `Unknown models command '<name>'.`
- `models` options only come as `--name value` (no `=`), a value may not start with `--`, a repeat is `Duplicate option '--tool'.`, and an option the subcommand does not take is `Unknown models option '<arg>'.`.

## Output

Results go to stdout, one line per file or fact, with these prefixes. Messages are written exactly as shown. There is no color, no spinner and no `--json`.

| line | meaning |
|---|---|
| `CREATE <path>` | A new file was (or with `--dry-run`, would be) written. |
| `UPDATE <path>` | A file the CLI owns and the user left alone was refreshed. |
| `UNCHANGED <path>` | The file already has the wanted content. |
| `CONFLICT <path>: <why>` | The file was left alone. Reasons: changed since install, a link or directory in the way, a linked parent folder, not valid UTF-8, unmatched block markers, or (init-project) it already exists. |
| `APPEND <path> (Orchestra block; your content is kept)` | A managed block was added to the end of the user's `CLAUDE.md` or `AGENTS.md`. |
| `UPDATE <path> (Orchestra block only)` | The block was refreshed, the rest of the file untouched. |
| `BACKUP <path> -> <backup>` then `REPLACE <path>` | `--backup` moved the user's file aside and wrote the new one. The two lines are one write, separated by a bare `\n`. |
| `REMOVE <path>` | uninstall deleted a file (or would). |
| `REMOVE Orchestra block from <path>` | uninstall cut the block out of a user file. |
| `PRESERVE <path>: <why>` | uninstall or install kept a file the user changed. |

Closing lines: `Install complete: N file change(s)[ planned].`, `Uninstall complete: N unchanged CLI-owned file(s) [would be ]removed. Project files were not touched.`, `Project initialization complete: N file(s) created.`.

### Managed block

An existing `CLAUDE.md` or `AGENTS.md` that the CLI does not own is merged, never replaced. The block sits between a line that is exactly `<!-- orchestra:begin -->` and a line that is exactly `<!-- orchestra:end -->`. A marker mentioned inline in prose is not a marker. One begin and one end, in that order, is a block. Anything else is `CONFLICT ... unmatched Orchestra block markers`. The first line inside the block records how many newlines separated it from the text before, so uninstall restores the original bytes exactly, including a UTF-8 byte order mark and CRLF line endings. Files are written by staging a sibling and renaming it over the original. A file that is not valid UTF-8 is never rewritten.

### Ownership and the state file

Install records each file it writes in `state.json` as its absolute path and the SHA-256 of what it wrote. Uninstall and install trust only those records: a file is "owned" while its current hash still equals the recorded one. A file whose content merely matches (for example from an older installer) is not owned. The file is JSON written with indentation and property names `Version` and `Files`:

```json
{
  "Version": 1,
  "Files": {
    "C:\\Users\\me\\.codex\\AGENTS.md": "3f5a..."
  }
}
```

Paths compare case-insensitively on Windows. Two records for the same path with different hashes are an error: `State file has conflicting ownership records for <path>: <state file>. Review the records before re-running; configuration was not changed.` Invalid JSON is `State file is invalid JSON: <state file>. Move it aside after reviewing it; configuration was not changed.`

## Where things live

| variable | meaning |
|---|---|
| `AGENT_HARNESS_HOME` | The home directory install writes under. Default is the user profile. An empty or whitespace-only value counts as unset. |
| `AGENT_HARNESS_STATE_HOME` | The folder holding `state.json`. An empty or whitespace-only value counts as unset. |
| `XDG_STATE_HOME` | Linux and macOS only: `$XDG_STATE_HOME/agent-harness/state.json` when `AGENT_HARNESS_STATE_HOME` is unset. Without it, `~/.local/state/agent-harness/state.json`. An empty or whitespace-only value counts as unset. |

On Windows without `AGENT_HARNESS_STATE_HOME` the state file is `%LOCALAPPDATA%\agent-harness\state.json`.

Codex files go to `~/.codex` (instructions, agents) and `~/.agents/skills`. Claude Code files go to `~/.claude` (instructions, agents, skills). Cursor has no global location: `init-project --tools cursor` writes `.cursor/` in the project and `cursor-rules --print` prints the user rules.

## update

`orchestrate update` downloads `orchestrate-<rid>.zip` and `SHA256SUMS` from `https://github.com/jmpompeo/orchestra/releases/latest/download/` without credentials, requires the zip's SHA-256 to match its `SHA256SUMS` line, unpacks it in a temp folder, and replaces the running executable. Any failure leaves the executable alone and is exit 2 (`Could not download <asset> from <url> ...`, `SHA256SUMS does not contain <zip>.`, `Downloaded release checksum did not match SHA256SUMS; executable was not replaced.`, `Duplicate SHA-256 manifest entry: <name>`). On Windows the replacement is a detached `move` that runs after this process exits. The runtime id is `win-x64`, `linux-x64`, `osx-arm64` or `osx-x64`; any other machine is exit 2.

`--dry-run` prints one line and downloads nothing: `DRY-RUN: would anonymously download the latest stable public release for <rid>, verify SHA256SUMS, and replace this executable.` After a successful update it prints `Updated the CLI binary. Run 'orchestrate install --tools ... --dry-run' to preview configuration changes; update never changes configuration automatically.`

## models

`models inspect --tool T` prints, for each role (orchestrator, reviewer, worker, explorer, verifier), the configured and rendered model and effort, the installed agent file under `~/.<tool>/agents` with whether it drifted from the rendered template, and any evidence for the three stages `selected`, `requested`, `runtime-reported`. The orchestrator has no agent file. Missing evidence is `unavailable`. Nothing is created.

Evidence is a JSON object with an `observations` array. Each observation has non-empty strings `tool` (`codex` or `claude`), `sessionId`, `role`, `source`, `stage`, `model` without control characters, and an optional `effort` (missing or `null` is `unavailable`). A file without `observations`, such as token totals, is rejected.

`models candidate --config FILE` parses the proposed assignments (every `<TOOL>_<ROLE>_MODEL` once, ids matching `[A-Za-z0-9][A-Za-z0-9._:/-]*`), renders every agent template with them, and prints `unchanged` or `CHANGED` per role. The check is static and says so. `--results` takes an evaluate-efficiency report (`version` 1, `evidence` of `recorded-trials` or `synthetic-fixture-only`, `pooled`, `combined`, `batches`, `heldOut`, `unmatched`) and prints each comparison as reported and unverified.

## Errors

Every expected failure is one line on stderr, `Error: <message>`, exit 2. That covers bad arguments, rejected input, an unwritable path and a failed download. The message names the bad value and, where useful, what to run (`Unknown command 'x'. Run orchestrate --help.`). A stack trace means a bug.

## Exit codes

| code | meaning |
|---|---|
| 0 | Success. A `CONFLICT` that was left alone is still success. |
| 2 | Bad usage, rejected input or any other failure the command reported. |

## Prompts

`install` and `init-project` without `--tools` ask `Install for [c]odex, c[l]aude, curs[o]r, or [a]ll (comma-separated): ` and read one line. Accepted answers are the letters `c l o a`, the full names, or a comma-separated mix. Nothing else ever prompts. With redirected stdin the question is replaced by the error `Automated use requires --tools codex,claude,cursor (or all).`

## Encoding

When stdout or stderr is redirected, the CLI writes UTF-8 without a byte order mark on every platform, so a path with non-ASCII characters reaches a script intact (`JSON.parse` of `heartbeat status`, for one). The console code page is never changed, and a terminal keeps showing Unicode as before. Line endings are the platform's.

## Help

`orchestrate --help` (also `-h`, `help`, and no arguments) is one screen: what Orchestra is, usage, every command with one line, four examples, the exit codes and a pointer to `orchestrate help <command>`. `orchestrate <command> --help`, `-h` and `orchestrate help <command>` print the same text for a command: usage, what it does, each flag with its meaning, notes that matter (what is never overwritten, what is a preview), two or three real examples and the exit codes. No help line is wider than 100 columns. `orchestrate models --help` lists the two subcommands, each with its own help. Anything else after `help` (an unknown name, extra words) is the root help, exit 0, as before; a known command followed by extra words prints that command's help. A help word after a command's other arguments prints that command's help too, see How arguments are read.

## Agent skill

`src/Orchestrate/Skill/SKILL.md` teaches an agent when to use the tool, every command and flag including a summary of the heartbeat verbs, the output prefixes and the exit codes. `orchestrate skill` prints it, so `orchestrate skill > ~/.claude/skills/orchestrate/SKILL.md` installs it. An end-to-end test fails when a command listed in `--help` is missing from it.
