# Phase 99 — Claude-grade chat: gear, glow and Planner — CONTEXT

**Milestone:** v0.21.0 (new ROADMAP section; phase added 2026-12-06 at the owner's direction)
**Requirements:** SOTA-99-1 to SOTA-99-8
**Planning:** Ultrathink session `43ca4f8b-4f00-40d4-9c50-ab1a13603da6` (status: planned, 7-node graph, waves adopted below)
**Tracking:** Linear parent SPE-45153 under milestone issue SPE-41313; sub-issues SPE-45154 (99-01) to SPE-45159 (99-06); Notion mirror in the Agent Task Graph.

## Numbering note (read first)

This phase was briefed as "Phase 89" from grounding taken against the stale main worktree. On origin/main (8b378b35, v0.20.45) phases 85–98 are committed and closed — v0.18.0 Spaces, Avatars and Muse-clean UI (86–89), v0.19.0 Residual Closure (90–93), v0.20.0 SOTA Completion (94–98) — so Phase 89 already exists there (SOTA quality verification and merge, SPE-42596). The phase therefore takes the next free number, **99**, under a new v0.21.0 ROADMAP section. Substance, plan split and tracking parent are exactly as briefed; only the number moved.

## Owner decisions (HITL, 2026-12-06 — recorded verbatim)

- **Planner data = STRUCTURED**: real per-step status carried end-to-end from the engine's ACP plan entries (today AcpWireMapping/RemoteEngineHost flatten the plan update to markdown and PlanBlock.Steps is IReadOnlyList<string> with no status/ids). Path: Harness.Acp + EngineHost mapping → Contracts.Ui PlanBlock → both projectors (Sessions/HarnessEventProjection.cs, GenUi/UiFolder.cs) → Native + Web renderers. Providers-free.
- **Planner behaviour = FULL PLAN MODE**: approve/edit gate in the run path (Cursor-style). The first task of the gate plan MUST verify the engine return path (does Omp/ACP offer a plan-approval hook, or is the gate app-side — proposed plan held pre-run, user edits, approved plan submitted as the run's instruction) and build whichever the evidence supports.
- **Glow** = the Autonogrammer brand mark (Branding/AppIcon.cs, autonogrammer-mark-256.png) glowing whenever the agent is WORKING (all busy states: streaming, tool-running, queued — not only streaming), placed at the LEFT END of the StatusLine row above the composer (Native MainView thread column), paired with the StatusLine words + polite live region (motion never carries meaning alone). Mechanism: new accent Autonogrammer.Shadow.Glow token (both variants) + halo-layer opacity pulse catalogue entry with .reduced-motion override. Reconcile with PanelStateView's "Loading: static text, never a spinner" rule by scoping the mark to run-state.
- **Gear = STROKE** style matching the StatusGlyphs set; ONE shared gear glyph added to both glyph tables (Native Views/AgentPanel/StatusGlyphs.cs and Web UI Components/Rail/StatusGlyphs.cs); Web AgentRail sliders icon → gear; desktop MainView rail-footer inline filled gear path de-inlined to consume the shared glyph. Automation names/tooltips unchanged. Android inherits via shared MainView.
- **Surfaces = ALL chat surfaces incl. Cowork** (Native + Web; Android inherited).

## Ultrathink clarify defaults carried in (non-blocking; owner may override)

- Plan mode is **opt-in per session** (default runs flow as today; an armed session gates every proposed plan).
- While the agent waits on the user (approval or gate decision), the mark is **steady, not pulsing**; pulsing resumes when the agent works.
- The Planner panel is **expanded while a plan is active**, collapses to its progress count on completion; per-session collapse choice is remembered.
- If Omp plan entries lack stable ids, projectors fold updates by index-then-text matching, pinned by tests; after an app-side gate submission, the checklist binds to the submitted plan until the engine's next structured update supersedes it; the Web gate is inline panel state, not a dialog.

## Inventory grounding (measured 2026-12-06, read-only, on origin/main 8b378b35)

- **Gear:** desktop Settings opens from the MainView rail footer — its content already IS a gear, but a one-off inline filled Path, in a different style from the stroke StatusGlyphs set (12 glyphs, no Gear entry). Web is the outlier: AgentRail.razor's Settings button renders sliders paths. Android hosts the shared MainView, so it inherits the desktop button. No icon font/library exists; glyphs are hand-drawn paths plus the two StatusGlyphs tables.
- **Glow:** the brand mark already ships embedded (Branding/AppIcon.cs → autonogrammer-mark-256.png, used by AboutView and window icons; Web has the SVG in wwwroot/brand). The StatusLine row (MainView thread column, directly above the composer) has a free left end and already pairs muted status words with a polite live region. Busy signal exists: Session.State == Streaming drives ThreadHeaderView's StreamingIndicator (Phase 83); broader busy states live in the same session state. Shadow tokens today are neutral elevation only; Avalonia BoxShadows are not transition-animatable, so the glow animates a halo layer's opacity on the RunningPulse/SkeletonPulse keyframe precedent. PanelStateView's "Loading: static text, never a spinner" comment is a deliberate design rule — the mark is scoped to run-state so the rule stands unamended.
- **Planner:** the ACP plan update's structured entries are flattened to markdown in Harness.Acp/AcpWireMapping.cs and EngineHost/RemoteEngineHost.cs; PlanBlock.Steps is a flat string list (no ids/status/update-in-place); the two projectors (Sessions/HarnessEventProjection.cs, GenUi/UiFolder.cs) fold identically and both renderers are minimal (numbered prose card / plain list). The pipeline StageEvent timeline is statusful but shows plugin stages, not plan steps — it is not the Planner's data source, though its StageRow/StatusGlyphs presentation is the checklist idiom to reuse. The Checkpoints host is the precedent for a collapsible session panel docked above the composer.
- **Boundary:** the whole plan path (ACP → Sessions/GenUi → Contracts.Ui) is Providers-free; nothing in this phase requires touching src/Autonogrammer.Harness.Providers/** or Settings/Models views.
- **Process:** every execution PR bumps VersionPrefix strictly above main + matching CHANGELOG section (CI gate scripts/ci/check-version-bump.sh); local verification = FULL Native.Tests / UI.Tests / ArchitectureTests suites, never filter-only (Phase 83-03 lesson); build-test CI takes ~50–60 min.

## Locked design decisions

- One gear, two tables: the stroke Gear glyph is defined once per platform glyph table and consumed by every Settings affordance; no inline gear path or sliders icon survives (grep-verifiable).
- Tokens and catalogue remain the single source of truth: Shadow.Glow lives in AutonogrammerTokens.axaml (both variants); the halo pulse is a catalogue entry with its reduced-motion override in the same file; Web mirrors via the --autonogrammer-motion-* custom properties with reduced-motion zeroes.
- The checklist binds to the contract, never to markdown: renderers consume PlanStep records only, and the pinned panel and the transcript PlanBlock render the same steps with the same statuses.
- The gate never approves silently: no run starts from a proposed plan without an explicit Approve; edit affordances degrade honestly to what the verified return path carries.
- Shell structure, keyboard shortcuts, automation names/tooltips and existing bindings are frozen except where a plan explicitly changes a named affordance's icon.
- Waves (from the Ultrathink graph): Wave A parallel — 99-01, 99-02. Wave B — 99-03, then 99-04 on top of it. Wave C — 99-05 Web parity, then 99-06 verification + UAT.
