---
phase: 75-cowork-parity-projects-memory-schedules
plan: 75-11
subsystem: cowork
tags: [cowork, schedules, automations]
status: shipped_pending_verification
---

# 75-11 Summary

Plan `75-11-PLAN.md` (scheduler tick routes Cowork to a project-aware Cowork host with correct context /
memory policy; code scheduling retains `HeadAutomationSessions`) **shipped 2026-12-01** on branch
`residuals/dispatch-cowork-r19-r20-r22`: `ScheduledCoworkSessionStarter` (Session surface) creates a
project-aware session, records project/trusted-folders/memory-mode metadata, opens it and sends the
prompt; `AutomationsHost.AttachSessionStarters` + `AutomationRunner.RegisterSessionStarter` wire it at
head build (`AgentHead.BuildModelsAsync`); Code keeps `HeadAutomationSessions`.

## Shipped (this lane, 2026-12-01)

Artifacts absent on `origin/main` @ `c04095ba` now exist on this branch:

- `apps/Autonogrammer.Native/Cowork/ScheduledCoworkSessionStarter.cs` — Session-surface starter (project link, trusted folders, memory mode in metadata; open; send; cleanup on failure; fail closed when signed out or hostless).
- `tests/Autonogrammer.Native.Tests/Cowork/ScheduledCoworkSessionStarterTests.cs` — 6/6.
- `apps/Autonogrammer.Native/Composition/Automations/AutomationsHost.cs` — `AttachSessionStarters` seam.
- `src/Autonogrammer.Harness.Automations/Hosted/AutomationRunner.cs` — `RegisterSessionStarter` (at most one per surface).
- `apps/Autonogrammer.Native/Agents/AgentHead.cs` — attach at head build.
- `apps/Autonogrammer.Native/Cowork/CoworkSessionHost.cs` — `CreateScheduledSessionAsync` (metadata write, fail closed when signed out).

`docs/reference/cowork-projects-memory.md` and `CHANGELOG.md` now document the shipped scheduler starter behavior above.

## Verified in this session (2026-12-01, run-owned disposable services where DB-backed)

- `ScheduledCoworkSessionStarterTests` — 6/6 (create+meta+send, wrong-surface refusal, no-host refusal, signed-out refusal, cancelled-start silence, failed-open cleanup).
- `CoworkSessionHostTests` + Native composition suites — 209/209 (includes SessionTarget/Composition coverage).
- `Harness.Automations.Tests` — 404/404 (runner routing, SessionTargetTests, skip/isolation gates).
- `dotnet build Autonogrammer.Native` / `Native.Tests` Release `-warnaserror` — 0 warnings, 0 errors; `dotnet format --verify-no-changes` clean at commit time (see R-22 commit).
- `docs/reference/cowork-projects-memory.md` (Starter + hold notes) and `CHANGELOG.md` Unreleased updated for implemented behavior.

## Next step for the owning lane

Run the phase-75 gates in 75-RESEARCH.md at the merge head (locked restore, warnings-as-errors Linux build, throwaway Postgres suite, listed non-live suites, architecture, repo, licence and format checks, full bootstrap where available). 75-12 (R-22 sequencing dependent) remains a separate residual.
