# Milestone phases (Wave 1, 2026-11-28)

Status: Recorded 2026-11-28 — phase inventory across milestones; see per-milestone tables.


Read-only assessment from `.planning/ROADMAP.md` at `origin/main` (`ac1236c5`). No planning changes made.
Legend: DONE = checkbox `[x]`; OPEN = checkbox `[ ]` with sequenced outstanding work; BLOCKED = open with an external gate; SUPERSEDED/ARCHIVED as labelled in the roadmap.

## v0.9.x foundation (archived; Phase Details 1-19 + Progress table)

- DONE: Phases 1, 2, 3, 4, 5, 7, 10 (direct path), 11, 17, 18, 19 (status `tech_debt`, owner decides completion).
- SUPERSEDED: Phases 8, 9 (worker/Temporal removal), 15, 16 (ADR-0004, replaced by v0.10.0 Phases 22/24).
- BLOCKED (external): Phase 6 (no verified vendor secret-store), Phase 12 (OD-03 sign-in authority; criteria 1+3 met), Phase 13 (criterion 2; criterion 3 met), Phase 14 (production origin unset + OD-03).
- Milestones: v0.9.1 closed 2026-10-21, archived in `.planning/milestones/`; v0.9.2 audit `tech_debt`, completion awaits the owner.

## v0.10.0 Cross-platform UI (in progress)

- DONE: Phases 20, 21, 25, 25.1, 25.2, 25.3, 25.5, 25.6, 25.7, 25.8, 25.9.
- OPEN (sequenced outstanding work): Phase 22 (Desktop Heads), Phase 23 (Web head on shared layer + Vercel), Phase 24 (iOS/Android heads), Phase 25.4 (Build/Deploy/Image integrity — partial, PodmanDriverSection `:latest` blocked on GHCR access).

## v0.11.0 ADE harness (planned)

- OPEN (all sequenced, none started): Phases 26, 27, 28, 29, 30.

## v0.12.0 Cursor parity and quality bar (planned)

- OPEN (all sequenced): Phases 31, 32, 33, 35 (partial: criteria 1+4 partly met).
- OPEN with blocker note: Phase 34 (Remote Development — BLOCKED on OD-06; partly answered by Phase 58 design per ADR-0015).

## v0.13.0 Cursor 1:1 workspace and provider platform (planned)

- DONE: Phase 36.
- OPEN (sequenced, several partial): Phase 37 (criteria 1-4 verified, criterion 5 open), Phase 38, Phase 39 (partial), Phase 40 (partial, criterion 5 deferred on owner credentials OQ-71), Phase 41, Phase 42 (prototype until Railway confirms policy in writing), Phase 43.

## v0.14.0 Agent loop and Agent Panel (planned; revised 2026-10-26)

- DONE: Phases 45, 48, 50.
- OPEN (sequenced, partial): Phase 44 (criterion 2 has no recorded run), Phase 49 (partial).
- SUPERSEDED: Phase 46 (DR-1, no second surface). DEFERRED: Phase 47 (hosted API runs InMemory harness; record in `47-DEFERRED.md`).

## v0.15.0 Cursor completeness, brand and public launch (released 2026-10-28 as v0.15.0)

- DONE (with caveats as labelled): Phases 52, 53, 58, 64, 65.
- OPEN but milestone released (residual partials, sequenced follow-up work): Phases 51, 54, 55, 56, 57, 59, 60, 61, 62, 63 (each Partial per 2026-10-28 records).

## v0.16.0 Autonogrammer: accounts, Cowork and Dispatch (archived 2026-11-28 as `tech_debt`)

- ARCHIVED: 18 phases executed (66, 66.1, 66.2, 66.3, 66.4, 67, 68, 69, 70, 71, 72, 73, 74, 74.1, 75, 76, 77, 78). Two fully clean (66.1, 70); 28 residuals R-01-R-28 carried as tech debt (audit `.planning/milestones/v0.16.0-MILESTONE-AUDIT.md`).
- Follow-up owners named per residual (release owner, A05/A06, A07, A10, A11/A12, owner/human). Notable release-linked residuals: R-05 (66.4 PR CI not run), R-27 (Phase 78 Windows/macOS human install checklist), R-28 (platform-all expected-set note; re-run v0.20.0 asset check).

## v0.17.0 Omp RPC engine rearchitecture (planned 2026-11-23; executing)

- DONE: Phases 79 (verified 2026-11-24), 80 (verified 2026-11-24 with bootstrap caveat), 81, 82, 83, 84 (cutover gate flipped 2026-11-26; RPC default, ACP rollback; ADR-0038 accepted).
- No sequenced outstanding work in this milestone per the roadmap checkboxes.

## Summary

- Sequenced outstanding work lives in: v0.10.0 (22, 23, 24, 25.4), v0.11.0 (26-30), v0.12.0 (31-35), v0.13.0 (37-43), v0.14.0 (44, 49), v0.15.0 residuals (51, 54-57, 59-63), v0.16.0 residuals (R-01-R-28).
- Archived: v0.9.1, v0.16.0. Superseded: Phases 8, 9, 15, 16, 46 (and 34/47 in part). Blocked on external criteria: Phases 6, 12, 13, 14 (OD-03/production origin/vendor store).
- v0.15.0 and v0.17.0 are the only milestones with no open phase checkboxes; v0.17.0's label is a programme name (shipped line is 0.20.x, no version change authorised).
