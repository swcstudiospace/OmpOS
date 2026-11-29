# Phase 83 — Muse-grade UI: motion, polish and Muse-native features — CONTEXT

**Milestone:** v0.18.0 (phase added 2026-11-30 at the owner's direction; runs parallel to Phases 79–82 in its own worktree)
**Requirements:** SOTA-83-1 to SOTA-83-8
**Planning:** Ultrathink session `0ac27a46-d3ce-4666-ab31-7de5d8227311` (status: planned, 8-node graph, waves adopted below)

## Owner decisions (HITL, 2026-11-30)
- **Scope: ALL surfaces** — Desktop, Web and Android. (Owner tapped "All surfaces incl. Android", overriding the desktop-first default.)
- Import depth (default accepted): motion system + visual redesign (hierarchy/spacing/typography, state polish) + Muse-native touches (animated agent presence, Spaces-like session cards). Not a pixel-clone.
- Collision boundary (default accepted): no Providers data, no Settings/Models views.
- Reduced motion (default accepted): mandatory, OS-driven; the existing MotionPreference spine is the mechanism. No new user-facing motion toggle in this phase (Ultrathink clarify default: OS setting only — a toggle's natural home is in the excluded Settings surface).
- Ultrathink clarify defaults carried in: priority if trade-offs force a ranking = **hierarchy and spacing** first; light/dark **equal parity**; performance budget **60fps or degrade** to fade/instant.

## Inventory grounding (measured 2026-11-30, read-only)
- Tokens: `src/Autonogrammer.Native.Views/Themes/AutonogrammerTokens.axaml` (925 LOC) — Light (L13) + Dark (L423) dictionaries; families Color (547 refs), Brush, Size, Font, Space, Radius, Gap, Shadow (only 2 shadows); **no Duration/Easing/Motion family, no gradients**. Fonts embedded: DM Sans + Anybody + Mono. Accent purple `#6d28d9`, warm paper surfaces.
- Controls/styles: `Themes/AutonogrammerControls.axaml` (663 LOC) incl. the reduced-motion override block (~L623); per-surface styles are small (Kanban 97, AgentPanel 101, Composer 70, Shell SurfaceStyles only 9 LOC).
- Motion today: Kanban skeleton pulse (1.6s), AgentPanel running-glyph pulse (1.2s), one BrushTransition (100ms) ×4 selectors. **No easing, no transforms, no entrance/exit, no panel transitions, no streaming effects anywhere.**
- Motion governance (the asset to build on): `Presentation/MotionPreference.cs` + `MotionPreferenceResolver.cs`, `Settings/MotionOption.cs`, views add pulse classes only under Full motion, `tests/.../ReducedMotionTests.cs`, `tests/Autonogrammer.ArchitectureTests/HeadMotionTests.cs` (fails CI if a head constructs MainView without a MotionPreference or declares a transition without a reduced-motion override).
- Theme bug: `apps/Autonogrammer.Native/App.axaml` hardcodes `RequestedThemeVariant="Light"` while Dark tokens and `HeadSettings.ThemePreference` plumbing exist.
- Absent entirely: avatars (0 hits in src+apps), shimmer, typing indicator, ProgressBar. Present: cards (43 files), chips (36 files), Kanban-only skeletons, a Presentation Pets mascot state model with NO desktop view.
- Surfaces: MainView AXAML 484 + code-behind 1,808/859/362; Kanban ~1,384 LOC total; Composer 284+714; AgentPanel 2,612 total. Session card = `Views/Kanban/KanbanCardView.axaml`.
- Tests: Avalonia.Headless in `tests/Autonogrammer.Native.Tests` (per-surface harnesses exist: Shell, AgentPanel, Parity…); Web tests in `tests/Autonogrammer.UI.Tests` incl. `CssContractTests.cs`. **No screenshot/pixel testing exists** — visual verification is structural; first rendered-frame captures are new infrastructure if wanted (optional in 83-05, not a gate).
- Clean zone: everything under Native.Views, Presentation, apps/Native, tests is untouched by other sessions. ONLY forbidden file in flight: `src/Autonogrammer.Harness.Providers/Data/catalogue-us.json` (Providers session).

## Locked design decisions
- Tokens remain the single source of truth and live where they already live (Native.Views Themes for Avalonia; a generated/mirrored CSS custom-property sheet for Web, contract-tested — hand-duplication without a contract test is rejected).
- Motion is centralised: surfaces consume the transition catalogue + motion tokens; per-surface hand-rolled timings fail the literal scan (SOTA-83-1).
- Motion never blocks input, never shifts layout, never carries meaning alone; every animated cue has a static paired cue.
- Shell structure, keyboard shortcuts, bindings and semantics are frozen; this phase changes presentation only.
- The Pets mascot is out of scope unless 83-03 finds a zero-risk presence reuse; agent presence ships as avatar/presence + streaming indicator, not the mascot.
