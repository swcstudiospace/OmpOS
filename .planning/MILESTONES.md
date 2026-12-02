# Milestones

## v0.9.1 v0.9.1 (Shipped: 2026-10-21)

**Phases completed:** 5 phases, 15 plans, 10 tasks

**Key accomplishments:**
- Governed 15-project .NET 10 monorepo that restores locked, builds warning-free, formats clean, and bootstraps with one command
- Autonogrammer.Contracts owns the full D-03 surface with two kind converters and a source-generated JSON context; 26 of 26 tests pass with zero warnings.
- Layer-direction tests with live-gate proofs, a CI pipeline mirroring bootstrap plus audit/scan/compose gates, a validated Temporal compose stack, and the eight-file docs skeleton — bootstrap green over the finished tree.
- 2026-10-20 · **Agent:** sonic `P2Parser` · **Verified:** orchestrator
- 2026-10-20 · **Agent:** sonic `P2Harness` · **Verified:** orchestrator
- 2026-10-20 · **Agent:** sonic `P2Acp` · **Verified:** orchestrator
- 2026-10-20 · **Agent:** sonic `P2Rpc` · **Verified:** orchestrator
- 2026-10-20 · **Agent:** sonic `P2Sessions` · **Verified:** orchestrator
- 2026-10-20 · **Implementation:** gsd-executor `P2ApiOps` (parked mid-verification), completed by `P2WireParser` · **Verified by:** orchestrator (fresh test run, live smoke, code inspection)
- 2026-10-20 · **Implementation:** gsd-executor `P3Sandbox` (died mid-run), finished by `P3SandboxFinish` (hang fix), hardened by `P3Fix` (review criticals and warnings) · **Verified by:** orchestrator
- 2026-10-20 · **Implementation:** gsd-executor `P3Workflows`, then `P3Workflows-2` (revived after the first pass died), then `P3FixtureReexport` (provenance) and `P3Fix` (review criticals) · **Verified by:** orchestrator
- 2026-10-21 · **Implementation:** gsd-executor `P4UiRcl`; review fixes `P4Fix` and `P4Approval`; browser-driven fixes `P4Fix2` · **Verified by:** orchestrator (final integrated gate, browser smoke)
- 2026-10-21 · **Implementation:** gsd-executor `P4Web`; review fix `P4Fix` (incremental SSE, reconnect bound, origin validation, CSP); `P4Fix3` (web JSON decoding) · **Verified by:** orchestrator, in a real browser
- 2026-10-21 · **Implementation:** gsd-executor `P4EngineShell`; review fixes `P4Fix`, `P4Approval`, `P4Fix2` · **Verified by:** orchestrator (EngineHost tests; inspection for the MAUI head)

---

## v0.17.0 Omp RPC engine rearchitecture (Section complete 2026-11-27; tracked milestone remains v0.16.0)

**Phases completed:** 6 phases (79–84), 6 plans

**Key accomplishments:**
- RPC (`omp --mode rpc`) is the primary local engine transport behind `IOmpSession`; default flipped Acp→Rpc at the Phase 84 cutover gate (one commit, `69b844f0`); ADR-0038 Accepted same commit; `Harness:Adapter=Acp` rollback + remote boundary intact.
- PTY terminal engine + Herdr deleted; persisted terminal records render retired/read-only in both heads (OQ-527 closed).
- Per-plugin command parity proven over the frozen 19.1.1 capture; launch-plan byte parity; remote transports ACP-only (`AcprpcBoundaryTests`).
- Integration audit found + fixed two production breaks (remote composition + approval-capable default under the flip) with capability-based transport fallback and approval-site ACP pins.
- Audit: `.planning/v0.17.0-MILESTONE-AUDIT.md` (tech_debt; 21/23 requirements satisfied, RPC-84-2/84-4 partial with host/payload caveats; OQ-529 + OQ-526-83 open).

## v0.18.0 Spaces, Avatars and Muse-clean UI (Planned: 2026-12-01)

**Phases:** 86-89. Owner HITL: Space wraps WorkspaceSet, names unique per user, unified presets-only avatars, Desktop+Web, Linear P-SPE-6 source / Notion mirror.

## v0.19.0 Residual Closure (2026-12-02)
**Phases:** 90-93 (residuals R-14/R-15/R-17/R-18 code remainders + R-01..R-05 evidence). Human/host residuals remain owner actions.

## v0.20.0 SOTA Completion (2026-12-02)
**Phases:** 94-98. Provider descriptor contract, Dispatch.Client+Android, cloud guard, iOS scaffold (CI-proven), file-size cap ledger.
