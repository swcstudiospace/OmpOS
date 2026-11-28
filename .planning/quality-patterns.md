# Quality patterns (sourced only from the three files)

Source scope: `docs/quality/quality-bar.md` (quality-bar), `Directory.Build.props`
(props), `.planning/STATE.md` (STATE, gate-evidence lines only). No other source
was used. Line numbers below are as read at time of writing.

## Common gates (referenced by all options)

- `warnaserror-build`: `dotnet build Autonogrammer.Linux.slnf -c Release --no-restore -warnaserror` (quality-bar §1 row 1 re-check; STATE `STATE.md:685` gate command verbatim from `bootstrap.sh`).
- `locked-restore`: `dotnet restore Autonogrammer.Linux.slnf --locked-mode` (quality-bar §1 row 6; STATE `STATE.md:684`).
- `format-verify`: `dotnet format Autonogrammer.Linux.slnf --verify-no-changes --no-restore` (quality-bar §1 row 2; STATE `STATE.md:687`).
- `arch-tests`, esp. `SuppressionLedgerTests`: `dotnet test tests/Autonogrammer.ArchitectureTests/Autonogrammer.ArchitectureTests.csproj -c Release --no-restore --filter-class Autonogrammer.ArchitectureTests.SuppressionLedgerTests` (quality-bar §1 row 3 + §2 re-check line).
- `secret-scan` (CI-only): `gitleaks git --redact --exit-code 1` with pinned gitleaks 8.30.1 (quality-bar §1 row 4; STATE `STATE.md:689` lists it as "Outside the gate, CI only").
- `full-gate`: `./bootstrap.sh` exits 0 and prints `bootstrap: OK` (STATE `STATE.md:688`, `STATE.md:710`; release-gate record `STATE.md:265` — pinned gitleaks scan, `scripts/ci/repo-checks.sh`, locked restore, `scripts/ci/check-licences.sh`, warnings-as-errors Release build, `dotnet test Autonogrammer.Linux.slnf` 12215 total / 0 failed / 2 skipped, `dotnet format --verify-no-changes` clean, web-smoke API + Demo halves with axe-core).
- `banned-symbols` check: static `grep -n "BannedApiAnalyzers" Directory.Packages.props` + full proof via `warnaserror-build` surfacing analyzer diagnostic `RS0030` (quality-bar §1 row 5).

Build-hygiene facts (props): `TreatWarningsAsErrors=true` (`Directory.Build.props:20`), `EnableNETAnalyzers=true` (`:21`), `AnalysisLevel=latest-all` (`:22`), `EnforceCodeStyleInBuild=true` (`:23`), `RestorePackagesWithLockFile=true` (`:29`), `RestoreLockedMode=true` when `CI=true` (`:36-39`), `BannedSymbols.txt` for all projects and `BannedSymbols.NoProcess.txt` for all except `Autonogrammer.Harness.*`, `Autonogrammer.Sandbox`, `*Tests` (`:50-53`).

## Option A — Guard-and-map at boundaries

- When to use: only at a failure boundary whose contract is "never throw" or
  "preserve the cause" (background loops, fail-closed permission paths,
  best-effort cleanup, readiness probes). This is the only kept-`CA1031`
  rationale the quality-bar records (quality-bar §2 "Kept (136)" + decision
  table basis column, e.g. SUP-006/SUP-009/SUP-019/SUP-031 `PromptParser.cs` /
  SUP-033 `LocalPodmanComposeProvider.cs` / SUP-038 `ProcessRunner.cs`). Map the
  caught exception to the boundary's result/error state; never let it escape.
- Proving gate: `warnaserror-build` (a new uncovered `CA1031` fails the build
  under `TreatWarningsAsErrors`) **plus** `SuppressionLedgerTests` (a kept
  `CA1031` `#pragma`/`[SuppressMessage]` must have a kept SUP row keyed by file
  and rule; quality-bar §2 scope + §2 re-check). STATE confirms both are gate
  steps (`STATE.md:685` build, §2-equivalent ledger enforcement via `arch-tests`).
- What NOT to do (anti-pattern): bare `catch (Exception)` that swallows the
  cause, logs-and-continues outside a declared never-throw boundary, or any new
  `#pragma warning disable` / `[SuppressMessage]` / `.editorconfig severity
  none` / `NoWarn` / `#nullable disable` without a kept SUP-row justification.
  Quality-bar states the ledger scope covers `#pragma`, `[SuppressMessage]`,
  `.editorconfig severity none` and that `NoWarn, #nullable disable,
  downgraded warnings = 0` (quality-bar §2 counts table); `SuppressionLedgerTests`
  fails the gate when a suppression has no kept row or vice versa.

## Option B — Adapter isolation (banned-API confinement)

- When to use: when code needs an operation the repo bans by default
  (Newtonsoft; `Task.Result`; `Task.Wait()`; `Process.Start(string)` via
  `BannedSymbols.txt`, and `System.Diagnostics.Process` via
  `BannedSymbols.NoProcess.txt`). Confine the call to the exempt owner named in
  props (`Autonogrammer.Harness.*`, `Autonogrammer.Sandbox`, `*Tests` for
  `NoProcess`; quality-bar §1 row 5 cites `Directory.Build.props:38-39`) and
  expose a narrow non-banned seam to the rest of the repo. The three files
  support this option **only** as banned-symbol scoping — they do not describe
  a general "Adapter" pattern, interface, or directory layout.
- Proving gate: `banned-symbols` check — full proof is `warnaserror-build`
  emitting the analyzer's banned-API diagnostic (`RS0030`) on any use outside
  the exempt set (quality-bar §1 row 5). Static cross-check: `grep -n
  "BannedApiAnalyzers" Directory.Packages.props` (quality-bar §1 row 5 proof
  cites `Directory.Packages.props:69`).
- What NOT to do (anti-pattern): calling a banned symbol from a non-exempt
  project; widening the `NoProcess` exemption condition in props; silencing
  `RS0030` with `NoWarn`, `#pragma`, or `[SuppressMessage]` instead of routing
  through the exempt owner. All three silencers are ledger-enforced
  (quality-bar §2), and props shows the exemption list is closed
  (`Directory.Build.props:50-53`).

## Option C — Idempotent tracker / CI operations

- When to use: for any tracker/ledger write and any CI step that must be
  re-runnable with identical results: locked restores, deterministic builds,
  and ledger rows keyed by stable identity, not by position.
  - Ledger identity: SUP rows are "keyed by file and rule, never by line, so
    edits above a suppression do not invalidate its row" (quality-bar §2
    intro). Keep that key stable across edits.
  - Repeatable CI: `RestorePackagesWithLockFile=true`
    (`Directory.Build.props:29`) + `RestoreLockedMode=true` when `CI=true`
    (`:36-39`) enforced by `locked-restore`; `Deterministic=true` (`:24`).
- Proving gate: `locked-restore` (fails on drifted/unlocked graph; quality-bar
  §1 row 6) **plus** `full-gate` (`./bootstrap.sh` exit 0 / `bootstrap: OK`;
  STATE `STATE.md:688`, `STATE.md:710`, release record `STATE.md:265`) **plus**
  `SuppressionLedgerTests` for the ledger half (kept rows match the tree by
  file+rule; quality-bar §2 re-check). CI-only tail (`secret-scan`,
  vulnerable-package list, compose validation) is proven only in CI per STATE
  `STATE.md:689` and quality-bar §1 row 4 — do not claim it from a local run.
- What NOT to do (anti-pattern): restoring/building without `--locked-mode` /
  `-warnaserror`; keying tracker rows by line number (breaks on any edit
  above); hand-editing generated lock/notice/SBOM outputs instead of the repo
  generators (STATE CI record notes `THIRD-PARTY-NOTICES.md` /
  `docs/legal/sbom.spdx.json` are regenerated by the repo generators); treating
  a local `./bootstrap.sh` pass as proof of the CI-only steps
  (`secret-scan`/compose/vulnerable-packages).

## Option D — Small-function splits

- Not supported by the three source files. None of `docs/quality/quality-bar.md`,
  `Directory.Build.props`, or the gate-evidence lines of `.planning/STATE.md`
  documents a function-size limit, complexity budget, split/refactor rule, or a
  corresponding gate command. Per the assignment, no gate and no anti-pattern
  is invented for this option.
- Closest related facts (not function splits, do not cite as such):
  `EnforceCodeStyleInBuild=true` (`Directory.Build.props:23`) and
  `format-verify` enforce style/format, not size; `EnableNETAnalyzers` /
  `AnalysisLevel=latest-all` (`:21-22`) enforce analyzer rules, none of which
  the quality-bar lists as a size/complexity rule (its kept-rule inventory is
  `CA1031/CA2000/CA1515/CA5394/CA2100/CA1711/CA1034/VSTHRD003/MA0004/CA2007`
  plus `.editorconfig CA1303/CA1707/CS1591/CA1062`; quality-bar §2).
- Proving gate: none in source — say so rather than naming one.
- What NOT to do: do not present a split as "proven by the quality gate"; any
  split still has to pass the common gates (`warnaserror-build`,
  `format-verify`, `arch-tests`, `full-gate`) like any other edit.
