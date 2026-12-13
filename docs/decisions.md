# Decisions

Newest first. Each entry says what was decided, why, and the evidence. Superseded entries stay, marked as such.

## 2026-12-12: callers see no difference; help is the only planned change

`orchestrate` was rebuilt from `src/AgentHarness` onto the dotnet-cli-template layout (vertical slices under `src/Orchestrate/Features`, XenoAtom.CommandLine, NativeAOT). For every input that is not a help or version request, stdout, stderr, exit code and written files stay byte-identical to the old exe. The prep and kickoff skills, the Node launchers (`JSON.parse` of `heartbeat status`), the installers and people's scripts all read that output, and nothing in the rebuild needed it to change.

What did change, on purpose: per-command and per-verb help (`orchestrate <command> --help`, `orchestrate help <command>`, `orchestrate heartbeat <verb> --help`), `--version`, `orchestrate skill`, and the release binary is NativeAOT instead of a self-contained single-file bundle.

Evidence: the parity corpus in `tests/Orchestrate.Parity` runs the same scenarios against the old exe (to prove the goldens) and the native exe, in `dotnet build.cs ci`.

## 2026-12-12: the old implementation stays as the oracle until a follow-up deletes it

`src/AgentHarness` and its tests are untouched by the rebuild and still build (an empty `Directory.Build.props` in each keeps the repo-wide props out). `build.cs ci` builds it to `artifacts/legacy` and runs the parity corpus against it first. Once the native exe has shipped in a release without a regression, a separate PR deletes `src/AgentHarness`, `tests/AgentHarness.Tests` and the legacy parity step. Releases of older tags (recovery runs) still publish the old project.

## 2026-12-12: legacy quirks are contract

Odd but observable behavior was kept, with a `kept from previous implementation:` comment where it is not obvious: flags are parsed before the command name is checked, every config command accepts every config flag, `CONFLICT` exits 0, the install summary's trailing space, the `[l]aude` prompt typo, `heartbeat` value flags rejecting values that start with `--`. `docs/specs/cli.md` lists them. Fixing any of them is a behavior change for its own PR.

Heartbeat also refuses run dirs under a symlinked ancestor, which includes macOS `/tmp` and `/var`; the tests resolve their temp root to the real path (`tests/Shared/RealTempRoot.cs`) instead of changing that.

## 2026-12-12: no UTF-8 console encoding

The template's `Program.cs` forces UTF-8 on stdout. The old exe wrote redirected output in the console code page on Windows, so non-ASCII paths came out differently. The line was removed to keep output identical. Switching to UTF-8 is a reasonable follow-up, as its own change.

## 2026-12-12: heartbeat parses its own flags

XenoAtom cannot turn off strict option parsing for one command, and its messages differ from the ones agents already handle (`--x requires a value.`, `--x is not valid for heartbeat <verb>.`). `Route.From` sends non-help `heartbeat` calls to a line-for-line port of the old option parser (`Features/Heartbeat/Args/OptionParser.cs`); XenoAtom only renders heartbeat help. Config commands and `models` do the same through `Cli/Arguments`.

## 2026-11-24: NuGet advisories are warnings locally, errors in CI

The SDK ships `Microsoft.DotNet.ILCompiler`, so an advisory on it (GHSA-p3jp-9v83-76w9 on 10.0.12, SDK 10.0.401) can't be fixed by bumping a package, only by updating the SDK. With `TreatWarningsAsErrors` it broke the template's post-create restore on any machine with that SDK. `Directory.Build.props` now keeps NU1901-NU1904 as warnings unless `CI=true`, so a scaffold restores and the advisory still shows, while CI (where setup-dotnet installs the latest patch) still fails on one.

Evidence: `dotnet new s3-cli` on SDK 10.0.401 restored with a NU1903 warning and `dotnet build.cs ci` passed; `CI=true dotnet restore` still failed with NU1903.

## 2026-10-05: NativeAOT with the XenoAtom stack

The tool publishes as one NativeAOT binary and uses `XenoAtom.CommandLine` for parsing and `XenoAtom.Terminal` (+ `.UI` for the spinner and prompts) for output. All of them publish with zero IL2xxx/IL3xxx warnings, which matters because warnings are errors here. JSON is source-generated, and there is no hosting, DI container or logging framework, which keeps startup fast and the binary small.

