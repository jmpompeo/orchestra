# Agent context

## Product and boundaries

- Purpose: Orchestra is a single native binary, built with .NET 10, that installs portable AI-engineering workflow configuration for Codex, Claude Code, and Cursor.
- In scope: the CLI, embedded configuration assets, skills, project templates, tests, and GitHub workflows in this repository.
- Out of scope: users' global configuration except through an explicit CLI command; project-local files except through `init-project --apply`; external releases and GitHub settings.
- Work/personal boundary: this is a public repository. Do not add credentials, personal data, customer data, internal hostnames, tickets, logs, transcripts, or proprietary procedures.

## Architecture map

- Entry points: `src/Orchestrate/Program.cs` starts the CLI; commands live in vertical slices under `src/Orchestrate/Features/<Command>/`, shared code (ownership state, asset installation) in `src/Orchestrate/Shared/`, and argument routing and help text in `src/Orchestrate/Cli/`. The agent skill text printed by `orchestrate skill` is `src/Orchestrate/Skill/SKILL.md`.
- CLI project: `src/Orchestrate/Orchestrate.csproj` targets .NET 10, publishes NativeAOT, and embeds `global/`, `skills/`, `project-template/`, and `models.conf` as assets. The persistent `agent-harness` state identity is a compatibility boundary. `src/AgentHarness` is the previous implementation, kept unchanged as the parity oracle until a follow-up PR deletes it.
- Configuration assets: `global/` holds personal-tool defaults and agent templates; `skills/` holds portable skills; `project-template/` holds files created by `init-project`.
- Model assignments: `models.conf` is the single source of truth for model assignments rendered into installed agent definitions.
- Tests and delivery: `tests/Orchestrate.Tests/` (TUnit) holds the unit tests, `tests/Orchestrate.E2E/` runs the published native exe, and `tests/Orchestrate.Parity/` is the black-box corpus run against both the legacy and native exes. `.github/workflows/ci.yml` runs `dotnet build.cs ci` plus the legacy `tests/AgentHarness.Tests/` suite until that project is deleted; `.github/workflows/release.yml` uses Release Please and publishes NativeAOT platform archives.
- Distribution: public stable GitHub Releases include `install.sh` and `install.ps1`; installation and self-update use anonymous HTTPS downloads and verify platform archives against `SHA256SUMS`. GitHub CLI credentials are not a user prerequisite.

## Commands

- Build: `dotnet build.cs build` (targets: restore, build, test, e2e, publish, parity, ci; `dotnet build.cs ci` runs the whole loop; add `--agent` for one plain line per step)
- Test: `dotnet build.cs test` (unit), `dotnet build.cs e2e` (published native exe), `dotnet build.cs parity`
- Legacy test (still in CI): `dotnet run --project tests/AgentHarness.Tests/AgentHarness.Tests.csproj --configuration Release`
- Run the CLI from source: `dotnet run --project src/Orchestrate -- --help`
- Package: the release workflow runs `dotnet publish src/Orchestrate/Orchestrate.csproj --configuration Release --runtime <rid>`; `dotnet build.cs publish` does the same locally.

## Sensors and validation tiers

### Fast: run before handoff

- Format: unknown.
- Type-check/static analysis: unknown.
- Fast targeted test: `dotnet build.cs test`.
- Security or dependency check: unknown.

### Full: run before integration when risk warrants it

- Full test suite: `dotnet build.cs ci`, plus `dotnet run --project tests/AgentHarness.Tests/AgentHarness.Tests.csproj --configuration Release` while the legacy project exists.
- Build/package: `dotnet build.cs build` and `dotnet build.cs publish`; release packaging is performed by `.github/workflows/release.yml`.
- Integration, end-to-end, or contract test: `dotnet build.cs e2e` (native exe) and `dotnet build.cs parity` (`tests/Orchestrate.Parity`).

### Architecture and behaviour

- Preserve ownership safety: global installation updates only CLI-owned, unchanged regular files; conflicting, modified, linked, or unsafe paths are preserved. Project initialization creates missing selected-tool files only.
- Preserve compatibility boundaries: do not rename `$bootstrap-agent-harness`, `AGENT_HARNESS_*` variables, or the established `agent-harness` state identity unless an approved migration changes them. The internal namespace is `Orchestrate` in `src/Orchestrate`; the legacy project keeps `AgentHarness` until it is deleted.
- Approved fixtures: `project-template/docs/approved-fixtures/README.md` defines the fixture convention.
- Manual acceptance: use `--dry-run` before installation changes; verify an update archive against `SHA256SUMS`; use `--apply` only after reviewing `init-project` output.
- Bootstrap installers replace only a safe, unambiguous, user-owned executable, never edit PATH or profiles, never install prerequisites or configuration, and must provide corrective instructions when refusing an operation.

## Engineering constraints

- Runtime/toolchain: .NET 10; project files and GitHub workflows are the source of truth.
- Required conventions: use Conventional Commits for release-relevant changes; `models.conf` is the only file maintainers edit for model assignments, then rerun the installer.
- Dependency policy: unknown.
- Compatibility/migration: external product, command, release artifacts, and repository slug use Orchestra and `orchestrate`; `AGENT_HARNESS_*` variables and the persistent `agent-harness` state identity remain unchanged unless an explicit migration is approved.
- Generated files: installed agent definitions are rendered from templates and `models.conf`; Cursor commands are generated from canonical skill `SKILL.md` files. Do not hand-edit generated output.

## Risk tiers and definition of done

- Localized, low-risk changes need a targeted deterministic check.
- Module-level changes need a dependency-aware plan and deterministic checks.
- Cross-module, data, authorization, migration, external-API, security, billing, privacy, destructive, or production-impacting changes need proportionate review; changes affecting external systems require explicit approval.
- Done means the requested behavior is observable, relevant deterministic checks pass, documentation and migration implications are updated, and unrelated user changes are preserved.

## Evidence handoff and delivery

- Report deterministic checks with pass/fail evidence, behavioural evidence, independent-review findings when required, and checks not run with reasons.
- Do not commit, push, deploy, publish, merge, alter external systems, or perform destructive actions without explicit authorization.
- Secrets/PII handling: never place them in this public repository; inspect staged content before committing because `.gitignore` is not a secret scanner.
- Branch, format, lint, security, and release-approval policies: unknown.
