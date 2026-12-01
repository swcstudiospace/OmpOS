# Phase 85 — Supervision and desktop observability — SUMMARY

**Context:** `85-CONTEXT.md`. **Plan:** `85-01-PLAN.md`. Re-activates the superseded v0.18.0 SOTA-80 scope against current main (user decision 2026-12-01); the v0.17.0 Phase 80 (RPC wiring) is complete and untouched.

## Delivered (SOTA-80-1..6 as re-derived)
1. **Supervisor** (`Harness.Rpc/SupervisedRpcSession.cs` + `SupervisionOptions.cs`): wraps `IRpcSessionStarter` output; on terminal fault of an established session it best-effort aborts/restores the queue, respawns via starter, replays `switch_session` on the same session file, re-admits steering + follow-ups, retries once. Start failures pass through. Backoff 1s→30s, 3 silent attempts, circuit opens at 6 (budget exhausted → `ReviveFailed` + throw; next call starts a new cycle). Reconnect visible via `IsReconnecting` + `Reconnecting`/`Reconnected` events. `RpcHarnessSessionFactory` wraps every session. Found + fixed during implementation: a stale completed `_reviveTask` joined forever (only one revive ever ran) — join now skips completed tasks and clears by identity. 5 tests.
2. **Desktop file log** (`Native/Logging/FileLogger*.cs`): rolling 5×2 MiB, 14-day retention under `<state>/logs`, session/checkpoint ids via `BeginScope`; wired in `Program.Main` + `AgentHead`. 4 tests.
3. **Crash handling** (`DesktopCrashHandler.cs`, `CrashRecovery.cs`): AppDomain + TaskScheduler + Avalonia dispatcher → Critical log + `crashes/crash-*.log` marker; `AgentHead.RecoveredFromCrash` exposes the newest marker for the session surface. Async-void audit: 4 real offenders found and eliminated via new `UiAsyncGuard` (Native.Views) — the single fire-and-forget boundary; `NoProductionMethodIsAsyncVoid` arch test. UI offer of restore: runtime contract done; visual dialog is a presentation follow-up (see below).
4. **Coverage floor** (`scripts/ci/check-coverage.py` + `coverage-floors.txt` + `test_check_coverage.py` + CI step): per-assembly floors for all `Harness.*` + `Sessions` prod assemblies, measured 2026-12-01 (Debug, no live services) minus 2 points. Gate verified green on a full Release coverage run and red on a doctored report. coverlet.MTP handshakes fail in this dev container (infra flakiness); measurement used `dotnet-coverage`. Excluded with reasons: platform-specific ComputerUse impls, service-backed Postgres stores.
5. **schemaVersion**: `CoworkSessionMetaStore` validates `CurrentSchemaVersion` on read/write paths and quarantines unknown versions (mirrors `AgentSessionStateFile`). Kanban: `IsUnsupportedContract` on `KanbanCardState` + `SetUnsupportedContract` + card text/a11y + view block. Tests: quarantine test + view test.
6. **Probe dedup + pin**: deleted `Harness.Rpc.OmpVersionProbe`; `OmpRpcClient` uses `Harness.OmpLauncher.OmpVersionProbe` (`--version`, timeout-aware) via a new same-layer allow-list entry. Pin policy: warn (new `VersionWarning` callback, forwarded to the trace log in Native composition) on non-19.1.x; hard-fail only on unparseable output or `negotiate_protocol` mismatch. Pin tests rewritten to warn-and-spawn; `IsPinnedRelease` retained as the predicate.

## Follow-ups (out of scope, recorded)
- Crash-restore visual dialog (runtime contract + `RecoveredFromCrash` ready; needs design).
- `VersionWarning` forwarding in the API host (no logger at that composition site).
- Postgres-backed coverage floors once CI measures with live services.
- `IsPinnedRelease` consumers: none left in prod; tests assert it unchanged.

## Verification (2026-12-01, worktree phase80 at origin/main 42d2e66b)
| Suite | Result |
|---|---|
| Harness.Rpc (incl. 5 new supervisor + rewritten pin tests) | 113 pass, 2 pre-existing skips |
| Harness.OmpLauncher | 64 pass |
| Cowork (incl. new quarantine test) | 126 pass |
| Presentation (incl. Kanban contract state) | 2656 pass |
| Architecture (incl. async-void absence, updated layer allow-list + count, SUP-897..899) | 126 pass |
| Native.Tests full (incl. file logger, crash, guard, contract view tests) | 2394 pass, 0 fail |
| Harness.ContractTests, EngineHost.Tests | 32 + 49 pass |
| `dotnet format --verify-no-changes` (solution) | clean |
| Locked restore (solution-wide) | clean; changed locks: Harness.Rpc, Harness.Rpc.Tests (+OmpLauncher ref) |
| Coverage gate | green on full Release cobertura; red on doctored fixture (negative control) |
| Python gate unit tests | 4 pass |
