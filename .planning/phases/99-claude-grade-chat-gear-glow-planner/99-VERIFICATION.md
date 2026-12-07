---
phase: 99-claude-grade-chat-gear-glow-planner
verified: 2026-12-08
status: passed
score: "SOTA-99-1..8 verified against evidence; one Phase 99 product defect found on current main and fixed at the root in this PR; human-verification items carried in 99-UAT.md"
covered_files:
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-CONTEXT.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-01-PLAN.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-02-PLAN.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-03-PLAN.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-04-PLAN.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-05-PLAN.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-06-PLAN.md"
  - ".planning/phases/99-claude-grade-chat-gear-glow-planner/99-UAT.md"
human_verification:
  - "Android on-device visual pass: gear, glowing mark and Planner panel on the shared MainView, both themes, reduced motion."
  - "Perceptual pass on the glow itself (halo strength at 55% accent alpha) on desktop and web, Light and Dark."
  - "Web plan-mode gate end-to-end in a real browser against a live engine, including the planning-prompt transcript mechanism noted in 99-UAT.md."
  - "Cowork plan-gate Approve once a host supplies the onSendPrompt gate channel (in-repo head does not construct CoworkConversationModel; Approve is honestly disabled until then)."
---

# Phase 99 — Verification (99-06)

*Evidence first, then verdict (ADR-0002). Verified on branch `phase99/verification-uat`, whose head is origin/main `07bbabc9` (v0.20.55) plus the one product fix described below. SDK 10.0.402, Release configuration. No live device, emulator, browser or screen-reader run is claimed: this repo has no screenshot/pixel testing, so visual verification is structural — the Avalonia.Headless harness, the bUnit/CSS contract tests and the governance scans — exactly as the phase context records. The items that need a human are named in `99-UAT.md`, not claimed here.*

*Status: passed — the full gate is green on this head, the governance scans report zero, SOTA-99-1..8 are traced to evidence below, and the human-verification items are carried in the UAT record.*

## What 99-06 changed

- This record and the UAT record (`99-UAT.md`), and the 0.20.56 version pin.
- **One product fix, Phase 99's own defect, found by this verification** (next section): `apps/Autonogrammer.Web/Services/WebSessionRuntime.cs` — the 99-05 gate-approval handler rewritten from an `async void` event handler with an unfiltered general catch into the file's own established pattern (a synchronous handler starting a self-observing `RunGateExecutionAsync`, faults reported through the `WebFailureText.IsExpected` filter). No behaviour change beyond fault plumbing: an approval still sends the gate's submission as an ordinary prompt, a refused submit still keeps its notice, and an expected fault is still reported rather than unobserved. No test was weakened; no suppression was added.

## Finding: current main did not build warnings-as-errors clean (Phase 99-05 defect)

The first gate run on unmodified origin/main `07bbabc9` failed the build with exactly two errors, both in the handler PR #73 (Phase 99-05) introduced:

| Error | Location | Rule |
|---|---|---|
| `async void` method | `apps/Autonogrammer.Web/Services/WebSessionRuntime.cs(312,24)` — `OnPlannerExecutionApproved` | VSTHRD100 |
| General exception catch | `apps/Autonogrammer.Web/Services/WebSessionRuntime.cs(321,9)` — same handler | CA1031 |

Attribution evidence:

- `git log -S 'OnPlannerExecutionApproved'` names exactly one commit: `ef3c4f1a`, the PR #73 squash merge (Phase 99-05). The defect is Phase 99-caused, so this plan fixes it here at the root rather than reporting it onward.
- PR #73's only recorded status check is the Muse Review (`pass`); the review gate merged it, and the warnings-as-errors build did not gate that merge. Main's own push CI run for PR #76 (`47882747400`, 2026-12-07) completed `failure`, consistent with this defect being live on main.
- After the fix, the same build exits 0 (receipts below) and the full suites run against the fixed binaries.

## Full gate

| Check | Command | Result |
|---|---|---|
| restore | `dotnet restore Autonogrammer.Linux.slnf --locked-mode` | exit 0 |
| build | `dotnet build Autonogrammer.Linux.slnf -c Release --no-restore -warnaserror` | exit 0 — Build succeeded, 0 warnings, 0 errors (before the fix: exit 1, the 2 errors above) |
| Native.Tests (full) | `dotnet test tests/Autonogrammer.Native.Tests -c Release --no-build` | exit 0 on re-run — 2,441 total, 2,436 passed, 5 skipped, 0 failed (first run: 1 failure, attributed below) |
| UI.Tests (full) | `dotnet test tests/Autonogrammer.UI.Tests -c Release --no-build` | exit 0 — 919 total, 919 passed, 0 failed |
| ArchitectureTests (full) | `dotnet test tests/Autonogrammer.ArchitectureTests -c Release --no-build` | exit 0 — 129 total, 129 passed, 0 failed (incl. `HeadMotionTests`, `WorkflowPinTests`) |
| Presentation.Tests (full) | `dotnet test tests/Autonogrammer.Presentation.Tests -c Release --no-build` | exit 0 — 2,728 total, 2,728 passed, 0 failed |
| Android head build | `dotnet build apps/Autonogrammer.Android/Autonogrammer.Android.csproj -c Release` | exit 0 |
| format (Linux solution) | `dotnet format Autonogrammer.Linux.slnf --verify-no-changes --no-restore` | exit 0 |

The 5 skipped Native.Tests are the pre-existing live opt-ins (AUTONOGRAMMER_LIVE_OMP / AUTONOGRAMMER_LIVE_ARTIFACT_SURFACE gates), unchanged from every earlier phase run.

### The one first-run Native.Tests failure — pre-existing flake, not Phase 99

First run: `LiveSteeringWiringTests.ASendNowToAChatWhoseOmpIsNotServingQueuesNothing` failed in teardown — `System.IO.IOException: Directory not empty` from `TempTree.Dispose()` (`Directory.Delete(Root, recursive: true)` with no retry) while the machinery under test still held files in the temp tree. Attribution evidence:

- The test's own assertions passed; the failure is purely the fixture's recursive delete racing a writer, on this shared 1.5-CPU box — the same load-flake class recorded for 99-03's integration run.
- Neither the test nor `TempTree` is Phase 99 code: `git log` shows them last touched by Phase 81 / agent-loop work (`b04d3ba1`, `a688b857`), and Phase 99's diff over `tests/Autonogrammer.Native.Tests/AgentLoop/` is empty.
- The isolated class re-run passed 4/4 (exit 0) and the full-suite re-run passed with 0 failed (exit 0), same binaries.

No fix is made here: the race belongs to the AgentLoop test fixture, not to this phase, and the plan's rule is that unrelated gaps are reported, not quietly patched. It is recorded here so the fixture's owner can add the retry the delete needs.

## Governance scans (SOTA-99-2, SOTA-99-8)

Run by hand at this head; each is also pinned by the named contract tests in the full suites above.

| Scan | Method | Result |
|---|---|---|
| Motion/duration/easing literals outside the token layer | `grep -E '(Duration\|Delay\|Easing)="[0-9]'` over `src/Autonogrammer.Native.Views` excluding `Themes/` | **zero** hits. `SurfaceMotionLiteralTests`, `MotionTokenTests` pin the migrated surfaces |
| Literal glow shadow on any surface | `grep BoxShadow` over Native.Views `.axaml` outside `Themes/` | **zero** literals — every use is a `DynamicResource` token reference (`Autonogrammer.Shadow.Popup`, `.Card`, `.Glow`) |
| Catalogue entries lacking an in-file reduced-motion override | `MotionStyles.axaml` selector sweep | every transition entry has its `.reduced-motion` override in the same file, incl. `motion-glow-halo` (line 177). The two keyframe pulse entries (`motion-stream`, `motion-glow-pulse`) carry no override by design: they are only ever *added* while motion is full — `WorkingMark` adds `motion-glow-pulse` only when attached and `!MotionProbe.IsReduced` — so under reduced motion they are absent, not paused. Pinned by `WorkingMarkTests`, `ReducedMotionTests`, `HeadMotionTests` |
| Gear glyph single-source | grep over both `StatusGlyphs.cs` tables + `MainView.axaml` + a `sliders` sweep of `src/` | exactly one `GearData` definition and one `[StatusIcon.Gear]` entry per table (Native `StatusGlyphs.cs:19,37`; Web `StatusGlyphs.cs:32,50`); **zero** `sliders` remnants; the desktop rail footer's Settings button renders the shared glyph through `StageIcon` — the only `<Path` left in `MainView.axaml` is the workspace folder icon, not a gear. Pinned by `StatusGlyphTests` (`TheDesktopSettingsButtonDrawsTheSharedGear`, `TheGlyphTableCarriesTheGear`), `GearGlyphTests` (`TheRailSettingsButtonDrawsTheGear`, `TheRailSourceKeepsNoSlidersIcon`) |
| No renderer parsing plan markdown | source read of both plan renderers | Native `Views/Blocks/PlanBlockView` and Web `Components/Blocks/PlanBlockView.razor` consume `PlannerProjection.RowsOf(Block)` — `PlanStep` records with status/priority — and contain no markdown reference. The checklist binds to the contract, never to markdown |

## Requirement trace — SOTA-99-1..8

| Req | Verdict | Evidence |
|---|---|---|
| **SOTA-99-1** One shared stroke Gear in both glyph tables; every Settings affordance renders it; inline gear and sliders gone; names/tooltips/shortcuts unchanged | **pass** | PR #67 (merge `9d37b77c`, v0.20.46, SPE-45154). Scan above at zero. Tests: `StatusGlyphTests.TheDesktopSettingsButtonDrawsTheSharedGear`, `GearGlyphTests.TheRailSettingsButtonDrawsTheGear` / `TheRailSourceKeepsNoSlidersIcon`; `RunControlNameTests` and `KeyboardFocusTests` (names/tab order) pass in the full Native.Tests run — the two tab-order expectations updated in 99-04 step over the new Planner toggle with the reason recorded in the assertions |
| **SOTA-99-2** `Autonogrammer.Shadow.Glow` in both variants; halo opacity pulse catalogue entry with in-file reduced-motion override; no literal glow/duration/easing anywhere | **pass** | PR #68 (merge `997c39f8`, v0.20.47, SPE-45155). Token at `AutonogrammerTokens.axaml:51` (Light `0 0 16 0 #8C6D28D9`) and `:485` (Dark `#8CA78BFA`) — each variant's AccentPurple at 55%. Catalogue `motion-glow-halo` + `motion-glow-pulse` in `MotionStyles.axaml` with the override at line 177. Scans above at zero |
| **SOTA-99-3** Brand mark at the left end of the StatusLine row (Native main chat + Cowork), glows in every busy state, steady while awaiting the user, static/absent idle, never shifts layout, paired with status words + polite live region; panel loading keeps "static text, never a spinner" | **pass** | PR #68. `WorkingMarkClassifier` truth table in `WorkingMarkClassifierTests` (Presentation.Tests, full run); `WorkingMarkTests` incl. the no-layout-shift pin across all three modes; `CoworkWorkingMarkTests` for the Cowork status row (the plan's fallback placement — Cowork has no StatusLine row). The PanelStateView rule stands unamended: the mark is run-state only, and its docs say so |
| **SOTA-99-4** ACP plan entries carried end-to-end as structured `PlanStep` records; both projectors fold in place by id (index-then-text fallback); shared-fixture parity; legacy persisted blocks still load | **pass** | PR #69 (merge `177bdba8`, v0.20.48, SPE-45156). `PlanProjectorParityTests` (`BothProjectorsProduceIdenticalPlanBlocks`, `UpdatesFoldInPlaceCarryingStatusAndPriority`, `StepIdsSurviveUpdates`, `NewUserTurnStartsANewPlanBlock`) folds one scripted session through both projectors demanding identical blocks; `PlanBlockLegacyJsonTests` (Contracts.Tests) covers the legacy string form via `PlanStepListConverter`. Recorded engine facts: priority was already on the wire and silently dropped by the frame parser (fixed by no longer dropping it); entries carry no ids, so the fold matches by index-then-text per the CONTEXT default |
| **SOTA-99-5** Pinned collapsible Planner panel above the composer (Native + Cowork): checklist reusing StageRow/StatusGlyphs, always-visible progress count, expanded while active, per-session collapse remembered, step click jumps to the transcript block; transcript PlanBlock renders the same steps/statuses | **pass** | PR #69. `PlannerPanelModelTests`, `PlannerPanelViewTests` (Native.Tests), `PlannerPanelTests` (UI.Tests) in the full runs; both renderers consume the same `PlannerProjection` rows (scan above) |
| **SOTA-99-6** Plan mode gates the run path on the verified return path; no silent approval; Reject/dismiss never approves and leaves the session able to chat; opt-in per session | **pass** | PR #70 (merge `e14859e8`, v0.20.49, SPE-45157). Return path verified **app-side**, on evidence recorded in the 99-04 plan record before gate code: the engine's only ACP plan-approval hook is an elicitation whose answer is a single approve/refine choice over a twelve-line preview — edited entries cannot round-trip — and live scripted sessions showed a plan-mode turn running to `end_turn` without ever blocking. `PlanGateModel` has no clock/timers; `PlanGateModelTests` pins `NoSubmissionExistsBeforeAnExplicitApprove`, `EditingNeverApproves`, `RejectDiscardsTheProposalAndSubmitsNothing`, `DisarmingWhileProposedDiscardsWithoutApproving`, `ObservationAndChurnNeverApprove`, `AFreshGateOverAPlanTreeStartsOffWithNothingHeld`, `EditedPlanIsWhatGetsSubmitted`; `AgentSessionRuntimePlanGateTests` pins no-run-without-approval at the runtime. Cowork caveat carried to UAT: Approve is disabled there until a host supplies the `onSendPrompt` channel |
| **SOTA-99-7** Web parity: CSS glow driven only by `--autonogrammer-motion-*` properties with reduced-motion zeroes (OS query and in-app setting); Web Planner panel + inline plan gate on the same structured contract; CssContractTests pin the new tokens/styles | **pass** | PR #73 (squash merge `ef3c4f1a`, v0.20.52, SPE-45158) — the Web panel and gate reuse the same `PlannerPanelModel`/`PlanGateModel`, so the no-silent-approval semantics are the desktop's, not a reimplementation. `CssContractTests.GlowTokensMatchTheDesktopGlow` and `WorkingMarkGlowIsTokenDriven` pin `--autonogrammer-shadow-glow` / `--autonogrammer-glow` to the desktop token values and the pulse to the RunningPulse token; `WorkingMarkTests`, `ThreadPlannerTests`, `PlannerPanelTests` (UI.Tests, 919/919 in the full run). One mechanism difference, recorded in the 0.20.52 changelog: a gated web turn shows the planning prompt as the turn's user message, where the desktop head echoes the user's own words. The handler defect PR #73 also carried is the finding above, fixed in this PR |
| **SOTA-99-8** Closeout: FULL suites pass with no filter-only sign-off, warnings-as-errors clean, governance scans zero, this trace + UAT over all surfaces/themes/reduced motion with the human remainder named honestly | **pass** | This PR: the full gate and scans above, this file, and `99-UAT.md`. The one build defect and one flake found on the way are recorded with their attribution rather than smoothed over |

## Process notes

- Every phase PR satisfied the version gate at its merge: #67 → 0.20.46, #68 → 0.20.47 (renumbered after the expected collision with #67), #69 → 0.20.48, #70 → 0.20.49, #73 → 0.20.52; this closeout pins 0.20.56 above main's 0.20.55.
- Merging changed mid-phase: PRs #67–#70 merged on full CI green under the phase's standing rule (Greptile skipped per standing policy); PR #73 was merged by the Muse Code Review gate, which is also how the build defect above reached main — the review score did not include the warnings-as-errors build. That is a process observation for the gate's owner, recorded here because this verification is where it surfaced.
- The hard boundary held for the whole phase: no file under `src/Autonogrammer.Harness.Providers/**` and no Settings/Models view was touched by any Phase 99 PR, this one included (its only product file is `apps/Autonogrammer.Web/Services/WebSessionRuntime.cs`).
