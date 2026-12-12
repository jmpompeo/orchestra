---
name: orchestrate
description: Use when you need to count the files under a directory, find its largest files, or check that dotnet and git are installed, using the orchestrate command-line tool.
---

# orchestrate

A small native CLI. Output is built for agents: plain text with no escape codes, one JSON object with `--json`, and a one-line summary on stderr.

## Commands

- `orchestrate stats <dir>` counts the files under a directory, adds up their size and lists the largest ones.
- `orchestrate doctor` checks that `dotnet` and `git` are installed. Exit 1 means a check failed and the error says how to fix it. `--json` prints one object per check.
- `orchestrate help <command>` is the same as `orchestrate <command> --help`: flags, examples and exit codes.
- `orchestrate skill` prints this file.

## Flags

- `--json` (stats, doctor) prints JSON on stdout, one object per line. Errors go to stderr as JSON.
- `--limit <n>` (stats) lists the largest `n` files, default 20, `0` for all.
- `--agent` forces agent output. `CLAUDECODE`, `CODEX_SANDBOX` and `CODEX_SANDBOX_NETWORK_DISABLED` env vars switch it on by itself.
- `--plain` forces plain output, `--verbose` streams child output to stderr.

## JSON shapes

`orchestrate stats src --json`:

```json
{"dir":"src","files":312,"bytes":58123,"largest":[{"path":"a/big.cs","bytes":9120}],"truncated":true}
```

Paths are relative to `dir` and sorted by size, then path. `truncated` is true when more files exist than `--limit` showed.

`orchestrate doctor --json` prints one line per check, then a `done` line. A failed step carries `error` and `hint`:

```json
{"event":"step","name":"dotnet","status":"ok","ms":193,"detail":"10.0.401"}
{"event":"done","ok":true,"summary":"all checks passed","ms":242}
```

Shapes only gain keys, so ignore the ones you do not know. An expected failure prints this to stderr:

```json
{"error":"directory 'nope' does not exist","hint":"try: orchestrate stats .","exit_code":2}
```

In text mode the same failure is two lines on stderr: `orchestrate: directory 'nope' does not exist`, then `  try: orchestrate stats .`. The hint is a command you can run.

## Exit codes

| code | meaning |
|---|---|
| 0 | success |
| 1 | a command ran and failed |
| 2 | usage error, the hint names the fix |
| 3 | cancelled |
| 4 | declined a confirmation |

The tool never prompts when stdin is redirected or in agent mode. A command that needs confirmation exits 2 and the hint names `--yes`.

## Examples

```sh
orchestrate stats .
orchestrate stats src --json
orchestrate stats . --limit 0 --agent
orchestrate doctor
```
