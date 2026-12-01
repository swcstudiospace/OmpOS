# Phase 85 — Supervision and desktop observability — CONTEXT

**Milestone:** new phase on current main (v0.17.0 sections 79–84 complete 2026-11-27; this phase re-activates the superseded v0.18.0 SOTA-80 scope against current code, per user decision 2026-11-30).
**Requirements:** SOTA-80-1 to SOTA-80-6 (re-derived from superseded v0.18.0 plan; see Discuss).
**Replaces:** `.planning/phases/80-long-running-sessions-supervision-and-observability/80-CONTEXT.md` (stale: paths/phase number predate the RPC cutover).

## Locked decisions (carried over, still valid)
- Supervision wraps `OmpRpcClient`/`OmpRpcSession` from outside; the protocol layer keeps terminal-fault semantics. Supervisor respawns omp, replays `switch_session` on the same session file, re-admits queued follow-ups via `abort_and_restore_queue`.
- Reconnect is a visible UI state, never silent (session card reconnecting/reconnected; Kanban stale/disconnected vocabulary).
- Observability target is parity of *diagnosability* with the API, not OTel export: rolling size-capped file log in the state dir with session/checkpoint ids in scope; global handlers that log and offer session restore.
- Coverage gate starts at the measured current level and ratchets only for `Harness.*` / `Sessions.*`; no repo-wide big-bang.
- Stage/graph files gain `schemaVersion`; plugin writers + C# observers change together; Kanban renders explicit unsupported-contract state. Graph ownership stays out of .NET.
- Omp pin: warn on newer minor, hard-fail only on `negotiate_protocol` mismatch; dedup the two `OmpVersionProbe` implementations.

## Discuss decisions (recorded 2026-11-30, defaults; user may override)
- Backoff: exponential 1s/2s/4s… capped at 30s; max 3 silent respawn attempts, then persistent reconnect state; circuit opens after 3 consecutive failed respawn cycles → "cannot revive" with manual retry action.
- Log retention: 10 MB total rolling (5 × 2 MB), 14-day retention, under the head state dir; session id + checkpoint id in every scope.

## Open for plan
- Exact supervisor owner (EngineHost vs Sessions vs new Harness.Supervision project) pending research.
- Coverage floor numbers pending measurement in-plan.
