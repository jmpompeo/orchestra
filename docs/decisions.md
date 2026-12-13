# Decisions

Newest first. Each entry says what was decided, why, and the evidence. Superseded entries stay, marked as such.

## 2026-12-12: eight odd behaviors of the config commands are fixed, each as a named delta

Parity was proven first, so these are changes against the old exe on purpose, not drift. Each is a named delta in `tests/Orchestrate.Parity/Deltas.cs` with a matcher that accepts only that change, a rejection test in `HarnessTests.cs`, scenarios that exercise it, and unit tests in `tests/Orchestrate.Tests`. A scenario opts in with `.Expect(id)`, and the goldens still come from the old exe (their `deltas:` header line is the only thing that changed in the old ones).

- `prompt-typo`: the prompt reads `Install for [c]odex, c[l]aude, curs[o]r, or [a]ll (comma-separated): `. The accepted answers did not change. A terminal is the only place this prompt appears, so the parity corpus (stdin always redirected) cannot show it; unit tests pin it and it has no entry in the registry.
- `summary-space`: `Install complete: N file change(s)[ planned].` has no trailing space.
- `unknown-command`: an unknown command is reported before any flag problem, echoed as typed, and with `Did you mean 'install'?` when a command is within two edits. Matching stays case-insensitive. Exit 2, stderr only. `--version` is still the version when it is the only argument. With anything after it, it is an unknown command like any other, so `--version extra` and `--version --bad` are `Unknown command '--version'...` (they were `Unknown option` errors; `--version --dry-run` already was the command error).
- `help-anywhere`: `--help` or `-h` anywhere in a config command line or a `models inspect` / `models candidate` line (even where an option's value would go) prints that help and exits 0, where it was `Unknown option '--help'.`, `Unknown models option '--help'.` or a missing-value error. Under `heartbeat <verb>` a help word that is not an option's value does the same (it was `--help requires a value.`); heartbeat's own option parser is untouched, it only sees calls that are not asking for help, and `--reason -h` still records the text `-h`.
- `strict-flags`: each config command accepts only the flags it reads (table in `docs/specs/cli.md`). The old exe accepted all of `--tools`, `--dry-run`, `--backup`, `--apply`, `--print` everywhere and ignored the ones a command did not use, which made `init-project --apply --dry-run` write files.
- `tools-value`: `--tools` followed by an argument that starts with `-` is `--tools requires a value.`; it used to be `Unknown tool '--dry-run'...`.
- `empty-env`: an empty or whitespace-only `AGENT_HARNESS_HOME`, `AGENT_HARNESS_STATE_HOME` or `XDG_STATE_HOME` counts as unset (whitespace is not covered by a parity scenario, which compares exact default paths; the unit tests pin it). The old exe used the empty string as a path, so on Windows `AGENT_HARNESS_HOME=` made install write `.codex` and `.claude` into the working directory and `AGENT_HARNESS_STATE_HOME=` kept `state.json` there (observed with the old exe: `status` printed `tracked at .codex` and `State file: state.json`; an empty `XDG_STATE_HOME` changed nothing on Windows, where it is not read).
- `utf8-output`: redirected stdout and stderr are UTF-8 without a byte order mark on every platform. `Cli/ConsoleStreams.cs` swaps in auto-flushing writers over the standard streams; the console code page is not changed and a terminal keeps its own writer. The old exe wrote the OEM code page on Windows, so `run-é日本` came out as `run-` plus replacement characters and question marks, and the em dashes in `cursor-rules --print` came out as hyphens.

Why each is safe for callers: nothing in this repository parses the output of a config command, the installers only print suggested commands, and the Node launchers and skills read `heartbeat` output, whose machine-readable lines (`status` JSON, the init path) are unchanged except for the encoding of non-ASCII characters, which is now what `JSON.parse` expects. Scripts that pass a flag a command ignored (`status --dry-run`) now get exit 2 at once instead of a silent no-op, which is the point of `strict-flags`.

Evidence: `dotnet build.cs ci` (unit, e2e, parity against the old exe to prove the goldens, parity against the native exe with every declared delta required to fire). Each fix was also mutation-checked: reverting its code change turns at least one test red.

## 2026-12-12: callers see no difference; help is the only planned change

`orchestrate` was rebuilt from `src/AgentHarness` onto the dotnet-cli-template layout (vertical slices under `src/Orchestrate/Features`, XenoAtom.CommandLine, NativeAOT). For every input that is not a help or version request, stdout, stderr, exit code and written files stay byte-identical to the old exe. The prep and kickoff skills, the Node launchers (`JSON.parse` of `heartbeat status`), the installers and people's scripts all read that output, and nothing in the rebuild needed it to change.

What did change, on purpose: per-command and per-verb help (`orchestrate <command> --help`, `orchestrate help <command>`, `orchestrate heartbeat <verb> --help`), `--version`, `orchestrate skill`, and the release binary is NativeAOT instead of a self-contained single-file bundle.

Evidence: the parity corpus in `tests/Orchestrate.Parity` runs the same scenarios against the old exe (to prove the goldens) and the native exe, in `dotnet build.cs ci`.

## 2026-12-12: the old implementation stays as the oracle until a follow-up deletes it

`src/AgentHarness` and its tests are untouched by the rebuild and still build (an empty `Directory.Build.props` in each keeps the repo-wide props out). `build.cs ci` builds it to `artifacts/legacy` and runs the parity corpus against it first. Once the native exe has shipped in a release without a regression, a separate PR deletes `src/AgentHarness`, `tests/AgentHarness.Tests` and the legacy parity step. Releases of older tags (recovery runs) still publish the old project.

## 2026-12-12: legacy quirks are contract

Partly superseded by the entry above: the eight quirks it names (flags before the command name, every flag on every command, the install summary space, the `[l]aude` typo, `--tools` taking any next argument, empty variables counting as set, and the encoding) are fixed. The rest stands.

Odd but observable behavior was kept, with a `kept from previous implementation:` comment where it is not obvious: flags are parsed before the command name is checked, every config command accepts every config flag, `CONFLICT` exits 0, the install summary's trailing space, the `[l]aude` prompt typo, `heartbeat` value flags rejecting values that start with `--`. `docs/specs/cli.md` lists them. Fixing any of them is a behavior change for its own PR.

Heartbeat also refuses run dirs under a symlinked ancestor, which includes macOS `/tmp` and `/var`; the tests resolve their temp root to the real path (`tests/Shared/RealTempRoot.cs`) instead of changing that.

## 2026-12-12: no UTF-8 console encoding

Superseded by `utf8-output` above: redirected output is now UTF-8 without a BOM, through writers over the standard streams, still without changing the console encoding.

The template's `Program.cs` forces UTF-8 on stdout. The old exe wrote redirected output in the console code page on Windows, so non-ASCII paths came out differently. The line was removed to keep output identical. Switching to UTF-8 is a reasonable follow-up, as its own change.

## 2026-12-12: heartbeat parses its own flags

XenoAtom cannot turn off strict option parsing for one command, and its messages differ from the ones agents already handle (`--x requires a value.`, `--x is not valid for heartbeat <verb>.`). `Route.From` sends non-help `heartbeat` calls to a line-for-line port of the old option parser (`Features/Heartbeat/Args/OptionParser.cs`); XenoAtom only renders heartbeat help. Config commands and `models` do the same through `Cli/Arguments`.

## 2026-11-24: NuGet advisories are warnings locally, errors in CI

The SDK ships `Microsoft.DotNet.ILCompiler`, so an advisory on it (GHSA-p3jp-9v83-76w9 on 10.0.12, SDK 10.0.401) can't be fixed by bumping a package, only by updating the SDK. With `TreatWarningsAsErrors` it broke the template's post-create restore on any machine with that SDK. `Directory.Build.props` now keeps NU1901-NU1904 as warnings unless `CI=true`, so a scaffold restores and the advisory still shows, while CI (where setup-dotnet installs the latest patch) still fails on one.

Evidence: `dotnet new s3-cli` on SDK 10.0.401 restored with a NU1903 warning and `dotnet build.cs ci` passed; `CI=true dotnet restore` still failed with NU1903.

## 2026-10-05: NativeAOT with the XenoAtom stack

The tool publishes as one NativeAOT binary and uses `XenoAtom.CommandLine` for parsing and `XenoAtom.Terminal` (+ `.UI` for the spinner and prompts) for output. All of them publish with zero IL2xxx/IL3xxx warnings, which matters because warnings are errors here. JSON is source-generated, and there is no hosting, DI container or logging framework, which keeps startup fast and the binary small.

