# Discovery Report — wave5/discovery (2026-11-28)

Scope: read-only discovery except this file. Sources: `.planning/ROADMAP.md` (1581 lines),
`.planning/STATE.md` (frontmatter + focus), `.planning/PROJECT.md:1-20`,
`.planning/MILESTONES.md`, `.planning/milestones/v0.16.0-ROADMAP.md`,
`.planning/LINEAR-MAP.md`, `gh` CLI, Linear MCP, Notion search.
No builds/linters/tests/formatters run. Nothing committed.

## 1. Milestone table

| Milestone | Status | Evidence |
|---|---|---|
| v0.9.1 | **archived** (closed 2026-10-21; merge of PR #1 pending at write time) | ROADMAP §Milestones; `.planning/milestones/v0.9.1-*` |
| v0.9.2 | **audit `tech_debt`** (2026-10-21); completion awaits owner; phases 6,12,13,14 blocked-external | ROADMAP §Milestones; `.planning/v0.9.2-MILESTONE-AUDIT.md` |
| v0.10.0 | **active** (in progress) | ROADMAP `## v0.10.0` header |
| v0.11.0 | **planned** (deferred/blocked items) | ROADMAP `## v0.11.0 (planned)` |
| v0.12.0 | **planned** (added 2026-10-22) | ROADMAP `## v0.12.0 (planned, ...)` |
| v0.13.0 | **planned** (added 2026-10-22) | ROADMAP `## v0.13.0 (planned, ...)` |
| ~~v0.14.0~~ | **superseded** 2026-10-26 (DR-1); label reused for agent-loop milestone | ROADMAP strikethrough + revision note |
| v0.14.0 (agent loop, revised) | **planned-built** (phases 44-50 records exist; 45,48,50 complete) | ROADMAP `## v0.14.0 (planned, ...revised)` |
| v0.15.0 | **released** 2026-10-28 as tag `v0.15.0` (5 complete, 10 partial, all with caveats) | ROADMAP `## v0.15.0 (released ...)`; `65-SUMMARY.md` |
| v0.16.0 | **shipped 2026-11-07; archived 2026-11-28 as `tech_debt`** (18/18 phases executed; 2/18 reqs satisfied, 16 partial; 28 residuals R-01–R-28; tag `v0.16.0`) | PROJECT.md:11,17; STATE.md focus 2026-11-28; `.planning/milestones/v0.16.0-MILESTONE-AUDIT.md` |
| v0.17.0 | **section-complete** 2026-11-27 (phases 79–84 closed as ROADMAP section; audit `tech_debt`; RPC default flipped, ADR-0038 Accepted); **not** a completed milestone | STATE.md focus 2026-11-26/27; `.planning/v0.17.0-MILESTONE-AUDIT.md` |

**Conflict C1:** STATE.md frontmatter still reads `milestone: v0.16.0 / current_phase: 78 / status: executing / last_updated: 2026-11-22` — stale vs the 2026-11-28 archive recorded in the focus text, PROJECT.md:11, and the archive commit. Frontmatter was never updated at archive time.

## 2. Phase table (ID | status | deps | evidence)

v0.9.2 (deps + status per ROADMAP Phase Details + Progress table):

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 1 | complete | — | Progress table 2026-10-21 |
| 2 | complete | — | Progress table |
| 3 | complete | — | Progress table |
| 4 | complete | — | Progress table |
| 5 | complete | — | Progress table |
| 6 | **blocked-external** (no verified vendor secret-store op) | Ph4, Ph5 | §Phase 6 + Progress |
| 7 | complete | — | Progress table |
| 8 | **superseded** 2026-10-21 | (was Ph6+Ph7) | §Phase 8 |
| 9 | **superseded** 2026-10-21 | (was Ph8) | §Phase 9 |
| 10 | complete (criterion 2 superseded) | (was Ph8) | §Phase 10 status 2026-10-21 |
| 11 | complete | — (owner gate OD-07) | Progress table |
| 12 | **blocked-external** (OD-03; Railway pause 2026-10-21, not recurred 2026-10-28) | Ph7, Ph8 | §Phase 12 + Progress |
| 13 | **blocked-external** (criterion 2; criterion 3 met) | Ph8, Ph12 | §Phase 13 status |
| 14 | **blocked-external** (origin unset, Railway pause) | Ph12 | §Phase 14 + Progress |
| 15 | **superseded** by ADR-0004 | — | §Phase 15 |
| 16 | **superseded** by ADR-0004 | (was Ph13+Ph15) | §Phase 16 |
| 17 | complete | Ph1–11 | Progress table |
| 18 | complete | Ph1–17 | Progress table |
| 19 | complete (`tech_debt`) | Ph17+Ph18 | Progress table |

v0.10.0:

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 20 | complete (7/7, `20-VERIFICATION.md` passed) | — | §Phase 20 status 2026-10-23 |
| 21 | complete (5/5) | Ph20 | §Phase 21 status 2026-10-24 |
| 22 | **deferred by owner** (met: crit 2 on X11; partial: crit 1) | Ph20, Ph21 | §Phase 22 status 2026-10-25 |
| 23 | **partial** (crit 1,2-gate,4,5 met; deploy crits blocked on API origin/deploys) | Ph20, Ph21 | §Phase 23 status 2026-10-25 |
| 24 | **partial** (local Android build met; Mac/iOS + device blocked) | Ph20, Ph21 | §Phase 24 status 2026-10-25 |
| 25 | complete (owner waiver on Ph22/24 deps) | Ph21,22,23,24 | §Phase 25 status 2026-10-25 |
| 25.1 | complete (findings register) | Ph25 | §Phase 25.1 |
| 25.2 | complete | Ph25.1 | §Phase 25.2 |
| 25.3 | complete | Ph25.2 | §Phase 25.3 |
| 25.4 | **partial** (GHCR `:latest` lookup blocked residual; gate run passed) | Ph25.3 | §Phase 25.4 |
| 25.5 | complete | Ph25.4 | §Phase 25.5 |
| 25.6 | complete | Ph25.5 | §Phase 25.6 |
| 25.7 | complete | Ph25.6 | §Phase 25.7 |
| 25.8 | complete | Ph25.7 | §Phase 25.8 |
| 25.9 | complete | Ph25.8 | §Phase 25.9 |

v0.11.0 / v0.12.0 / v0.13.0:

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 26 | **partial** (Agents-window feeder + cloud/remote blocked) | Ph21,22 (+Ph13 cloud) | §Phase 26 status 2026-10-27 |
| 27 | **partial** (editor+diff met; open-folder + inline-edit partial) | Ph21,22 | §Phase 27 |
| 28 | **partial** (crit 3,4 met; terminal/MCP-runner/setup-runner partial) | Ph21,22 | §Phase 28 |
| 29 | **partial** (no browser pane; completion/usage-history partial) | Ph26,27 | §Phase 29 |
| 30 | **deferred-in-writing** (crit 1,5 met; 2–4 deferred) | Ph20,26,29 | §Phase 30 |
| 31 | **partial** (host/registry unloaded by any head) | Ph21, Ph28 | §Phase 31 |
| 32 | **partial** (guards pass; nothing composes engine) | Ph26, Ph31 | §Phase 32 |
| 33 | **partial** (live launch met; registry/gateway unwired) | Ph28 | §Phase 33 |
| 34 | **blocked** (OD-06) + partial-by-design update 2026-10-28 (ssh/WS-live to session-open) | — (undecided protocol) | §Phase 34 |
| 35 | **partial** (crit 2,3 met; crit 1,4 partly met) | Ph20–33 | §Phase 35 |
| 36 | complete (6/6; crit 6 partial per parity audit) | Ph20,21 | §Phase 36 status 2026-10-27 |
| 37 | **partial** (replay+PTY met; herdr refs unwired; crit 5 open-by-design) | Ph36 | §Phase 37 |
| 38 | **partial** (chat/composer met; palette/catalogue partial) | Ph36,37 | §Phase 38 |
| 39 | **partial** (fakes met; lease-holder + 3 screenshots missing) | Ph36,37 (+Ph45,48; +Ph49 for crit 9) | §Phase 39 |
| 40 | **partial** (live-no-model-turn met; live-creds deferred OQ-71) | Ph36,37 | §Phase 40 |
| 41 | **partial** (model+text met; no view/art/licence) | Ph36,39 | §Phase 41 |
| 42 | **prototype-only** (library over fake client; live + Railway-confirm blocked) | Ph37,40 (+Ph13) | §Phase 42 |
| 43 | **partial** (web refs clean; mobile view/transport + Android dump missing) | Ph36,37,40 | §Phase 43 |

v0.14.0 (revised):

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 44 | **partial** (crit 2 fresh-clone run missing; rest met) | Ph21 | §Phase 44 status 2026-10-27 |
| 45 | complete | Ph44 | §Phase 45 |
| 46 | **partial** (crit 6 screenshots 2/8) | Ph44,45 | §Phase 46 |
| 47 | **deferred** (hosted routed harness blocked) | Ph46 + Ph13 | `47-DEFERRED.md` |
| 48 | complete (live, no model turn) | Ph44,45 + Ph33 | §Phase 48 |
| 49 | **partial** (fakes met; live-into-running-turn unverified, no model turn) | Ph46,48 (+Ph39) | §Phase 49 |
| 50 | complete (owner look not signed off, OQ-87–91 defaults) | Ph39,40,46,48 | §Phase 50 |

v0.15.0 (deps for 53–57,54,55 **need-verify** — Depends lines not re-read this pass):

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 51 | **partial** (web About page missing) | Ph50 | §Phase 51 |
| 52 | complete w/ caveats | Ph51 | §Phase 52 |
| 53 | complete | need-verify | §Phase 53 |
| 54 | **partial** (no Cloud/Remote web views) | need-verify | §Phase 54 |
| 55 | **partial** (source-commit + 2 screenshots missing) | need-verify | §Phase 55 |
| 56 | **partial** (no cloud discovery source; web palette empty) | need-verify | §Phase 56 |
| 57 | **partial** (no fake-omp load test; real-omp UNVERIFIED OD-07) | need-verify | §Phase 57 |
| 58 | complete w/ caveats (session opened live; no prompt turn) | Ph53 | §Phase 58 |
| 59 | **partial** (explorer/worktrees/merge unwired) | Ph58 + Ph56 | §Phase 59 |
| 60 | **partial** (worker live-checked; API blocked OD-03; no web list/form) | Ph58 + Ph57 | §Phase 60 |
| 61 | **partial** (Labs missing; web Worktrees/Ignore missing) | Ph56–60 + Ph53 | §Phase 61 |
| 62 | **partial** (omp validation of writer UNVERIFIED; no live key) | Ph61 + Ph53 | §Phase 62 |
| 63 | **partial** (4 mention kinds uncomposed; nothing live-observed OD-07) | Ph56–62 | §Phase 63 |
| 64 | complete w/ caveats (GitBook space not created — owner) | Ph51–63 | §Phase 64 |
| 65 | complete w/ caveats (GitHub CI fails at test services OQ-168; local gate is record) | Ph51–64 | §Phase 65 |

v0.16.0 (archived; deps per `.planning/milestones/v0.16.0-ROADMAP.md`; 74.1 deps **need-verify**):

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 66 | complete | — | archived checklist [x] |
| 66.1 | complete | Ph66 | archived checklist [x]; 66.1-VERIFICATION gaps closed 2026-11-20 |
| 66.2 | substantially complete | Ph66 | archived checklist [x] |
| 66.3 | substantially complete | Ph66.2 | archived checklist [x] |
| 66.4 | met 2026-11-19 / partial | Ph66.2+66.3 | archived checklist [x] |
| 67 | executed, criteria 1–8 run (human/live items open) | Ph66.1 (+Ph68 units) | archived checklist [ ] + §Phase 67 |
| 68 | executed (live Greptime + erasure entry open) | Ph66.1 | archived checklist [ ] + §Phase 68 |
| 69 | executed (screen-reader/pointer/shortcut human items open) | Ph67 | archived checklist [ ] + §Phase 69 |
| 70 | [x] on archived checklist **vs** "partial" in 2026-11-19 reconciliation — **Conflict C2**, both recorded | Ph69 (+Ph67; line truncated at read) | archived checklist [x]; STATE.md reconciliation table |
| 71 | partial | Ph67,68,70 | archived checklist [ ] + §Phase 71 |
| 72 | **blocked on owner action** | Ph70(+69), Ph68,67 | reconciliation verdict table |
| 73 | partial | Ph67,70 (+72 optional; +74 Dispatch) | archived checklist [ ] + §Phase 73 |
| 74 | partial (74-11 unshipped) | Ph67,68,69,70,72,73 | archived checklist [ ] + §Phase 74 |
| 74.1 | substantially complete (plan 03 unshipped) | need-verify ([INFERENCE]: Phase 74 follow-on) | reconciliation verdict table |
| 75 | partial (live-model + 75-11 open) | Ph67,68,69,70 | archived checklist [ ] + §Phase 75 |
| 76 | partial (live-model + omp-consumed rows HELD) | Ph75 + Ph69,70 | archived checklist [ ] + §Phase 76 |
| 77 | partial (SEC-77-04 open at 0 waivers; a11y human items open) | Ph67–76 + Ph66 | archived checklist [ ] + §Phase 77 |
| 78 | code written+reviewed; **no CI run**; gaps_found SC6-only (human checklist) | none (independent) | archived checklist [ ]; STATE.md T8783 focus |

v0.17.0 (section-complete):

| ID | Status | Deps | Evidence |
|---|---|---|---|
| 79 | complete (passed 2026-11-24) | — | Progress (v0.17.0) |
| 80 | complete w/ caveat (1 pre-existing Mcf failure proven at base) | Ph79 | Progress (v0.17.0); `80-VERIFICATION.md` |
| 81 | section-complete [x] | OQ-527 + UX states; independent of Ph80 | ROADMAP §v0.17.0 list |
| 82 | section-complete [x] | Ph80 | ROADMAP §v0.17.0 list |
| 83 | section-complete [x] | Ph80+82 | ROADMAP §v0.17.0 list |
| 84 | section-complete [x] (flip landed 2026-11-26; RPC default, ACP rollback) | Ph79–83 | Progress (v0.17.0); `84-VERIFICATION.md` |

Open residuals: R-01–R-28 carried as named tech debt (13 code-debt/host-proof, 5 re-run-budget, 10 owner/human); RPC-84-2/RPC-84-4 partial; OQ-529 + OQ-526-83 open.

## 3. Open-PRs table (`gh pr list --state open`, live 2026-11-28)

| PR | Title | Head → base | Checks observed |
|---|---|---|---|
| #45 | docs(phases): Wave 2 refresh leftovers (67/68/76) | `wave2b/verification-leftovers` → `main` | `build-test` pending (2 runs in progress); desktop linux/macos/windows pass |
| #36 | chore(deps): bump the actions group with 5 updates | `dependabot/...` → `main` | mixed across runs: one `build-test` fail + `image-scan` fail, one full-pass run; desktop jobs pass |

## 4. Required-checks list (live)

- **Branch `main` is NOT protected**: `gh api .../branches/main/protection` → 404 "Branch not protected" (verified twice 2026-11-28). Rulesets list is empty (`[]`).
- Consequence: there are **no GitHub-enforced required checks**; "green" is conventional only. This is pre-recorded in `.planning/ci-protection-snapshot.md` (peer-owned Wave 1 file; independently re-verified here for protection + rulesets only).
- Conventional merge-relevant `ci` jobs (`ci.yml`): `build-test` (same-repo PRs only), `android` (needs build-test), `desktop (linux/windows/macos)`; `image-scan` is push-only (post-merge, not a PR check); `codeql`/`scorecard` are manual+weekly only.
- Greptile is **not** a check (no job/step/config); process role only per PROJECT.md:68 (may be skipped with documented skip).
- Merge method in use: merge commits (`--merge` style; #40–#44 all merges).

**Conflict C3:** node-issue working assumption "Main is protected" (SPE-39748/50/51/52 text) is **false** on current `origin/main`.

## 5. Linear / Notion linkage state

- Linear v0.16.0 project `P-SPE-2` "Autonogrammer GSD roadmap (v0.16.0 phases 66-77)" + `.planning/LINEAR-MAP.md` (phase parents SPE-34890…SPE-34951, owner register SPE-34972, umbrella SPE-34831 for Phase 78). Per-issue live states **need-verify** (not re-read row-by-row this pass).
- Linear v0.17.0 project `P-SPE-3` (phases 79–84); planning nodes SPE-37728..SPE-37734; graph task page on Notion (linked, not edited).
- THIS graph (ut-ddd5efa633-b179ab9e) nodes exist with live statuses: SPE-39748 [n1] Done (+5 step sub-issues Done), SPE-39749 [n3] + SPE-39750 [n2] + SPE-39751 [n4] + SPE-39752 [n6] + SPE-39753 [n5] + SPE-39754 [n7] each with Backlog step sub-issues (verified via `list_issues --parentId` with narrow fields).
- Notion: tracker page "Autonogrammer — GSD Roadmap Tracker" found via search (Ming Chen's Space / Team HQ, updated 2026-11-24). Per-phase Notion record IDs **need-verify**.
- **Conflict C4:** brief claim "prior terminal graph ut-c8b157707e rows SPE-39305..SPE-39311 closed/merged" is **false** live: SPE-39305 Backlog, SPE-39306 Backlog, SPE-39307 Done, SPE-39308 In Progress, SPE-39309 Backlog, SPE-39310 Backlog (SPE-39311 unreadable this pass — parser error on control chars, **need-verify**).

## 6. Conflicts register

- C1: STATE.md frontmatter (v0.16.0/78/executing/2026-11-22) vs archive 2026-11-28 everywhere else.
- C2: Phase 70 [x]-complete (archived checklist) vs "partial" (2026-11-19 reconciliation).
- C3: "Main is protected" assumption vs unprotected `main` + empty rulesets.
- C4: "prior graph rows closed/merged" vs live Backlog/Done/In-Progress mix.

## 7. Verdict

### `EMPTY` — no ordered outstanding phase list exists under any active milestone.

Per-item rationale (every candidate group is terminal, externally blocked, owner-deferred, or archived without a sequenced successor):

1. v0.9.2 phases 6, 12, 13, 14 — blocked on external owner/vendor gates (OD-03 sign-in authority, verified vendor secret-store op, production origin); no unblock condition holds.
2. v0.10.0 phases 22 (owner-deferred), 23/24 (Mac channel / Windows runner / Android device hosts unavailable), 25.4 residual (GHCR access) — all host- or owner-gated.
3. v0.11.0 (26–30), v0.12.0 (31–35), v0.13.0 partials (37–43) — partials depend on the blocked items above (Ph13/OD-03/OQ-71/OQ-73); 30/34/47 are deferred-in-writing by design.
4. v0.14.0 partials (44: fresh-clone run; 46: 6 screenshots; 49: live-into-turn run) — each needs an owner/model-turn/host action; no milestone sequences them.
5. v0.15.0 partials (51, 54–57, 59–63) — milestone already released 2026-10-28; remainders are owner/host-gated with no follow-up milestone.
6. v0.16.0 (67–69, 71–78) — milestone **archived** 2026-11-28 as `tech_debt`; 28 residuals R-01–R-28 are carried as named debt with owners, not as sequenced phases.
7. v0.17.0 (79–84) — **section-complete**; RPC-84-2/RPC-84-4 partials + OQ-529/OQ-526-83 are audit-noted follow-ups with no planned milestone (PROJECT.md:17 — "no new milestone has been planned yet").

No phase anywhere is both (a) unblocked and (b) ordered by a current milestone. If a new milestone is scoped, its authoring pass re-derives the sequence from the residuals (R-01–R-28), the v0.17.0 audit deltas, and the blocked-item unblock conditions above. `[INFERENCE]` marks used only for the two flagged dependency cells; all statuses are file-evidenced.
