# Orchestra

Orchestra is a single native binary built with .NET 10, `orchestrate`, for installing
portable personal defaults, project adapters, subagent definitions, and skills
for evidence-driven debugging, feature delivery, project-harness bootstrapping,
and long-running sessions across Codex, Claude Code, and Cursor. The public
repository is available for developing or auditing the harness.

## Long-running sessions

Use `$prep` (or `/prep` in Claude Code or Cursor) to define a bounded run,
verify its checks and permissions, and create a local progress dashboard. Prep
starts a fresh `$kickoff` session when the tool supports it; Cursor users get
the choice of a measured SDK run or the exact command for a new Agent chat.
Kickoff follows the saved task plan and stop conditions. Run files stay in the
project under Git-ignored `.orchestra/runs/`.

The CLI generates the local dashboard. Prep and kickoff publish explicit
snapshots showing the accepted outcome, current work, next step, task evidence,
and any human action needed. Implementation, validation, and outcome status stay
separate; achievement requires evidence. Stale reports remain labeled as last
known information even if hooks or usage samples arrive. Time is wall-clock;
unavailable hooks do not mean work has stopped.

The dashboard records native token usage when the selected launch path can
report it: the bundled Codex app-server launcher or Goal checkpoints, Claude Code
telemetry, and Cursor SDK usage events. Codex CLI can report final usage from
JSONL. Manual Cursor Agent chat has no documented cumulative session token
feed, so the dashboard marks usage unavailable there. A token cap is accepted
only after prep proves a live source; it stops further work at the next safe
boundary, which may be after one request exceeds the cap.

See [the long-running session guide](INSTALL.md#prepare-a-long-running-session)
for setup, monitoring, budgets, and tool-specific behavior.

See [INSTALL.md](INSTALL.md) for setup, updates, project adoption, model
assignments, work/personal boundaries, and safe uninstall instructions.

## Develop

Run `dotnet build.cs ci` to restore, build, test, publish the native exe, and
check it against the legacy one (`dotnet build.cs <target>` runs a single step).
Commands live in `src/Orchestrate/Features/<Command>/`, with shared code in
`src/Orchestrate/Shared/`; the parity corpus is `tests/Orchestrate.Parity`.
`orchestrate <command> --help`, `orchestrate help <command>` and
`orchestrate skill` print per-command help and the agent skill text.

See [delegation evaluation](docs/delegation-evaluation.md) for the quality,
completion-speed, and token targets and the executable coding evals.
