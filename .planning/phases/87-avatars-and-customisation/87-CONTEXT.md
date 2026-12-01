# Milestone v0.18.0 — Spaces, Avatars and Muse-clean UI (added 2026-12-01)

Owner HITL 2026-12-01: Space = Claude-style identity/context container wrapping one Cursor-style WorkspaceSet (folders); Avatars unified for User/Agent/Space; surfaces Desktop Avalonia + Web Blazor via shared Presentation; trackers Linear source, Notion mirror; phases 86-89 (79-85 taken on main); merge via PR, Greptile skipped, all-green CI required.

## Phases
- 86 Spaces data and model: `Space` (Id, Name, Instructions, WorkspaceSetId, IconKey, ColorKey) in `Autonogrammer.Harness.Workspace` (`Autonogrammer.Workspace.Spaces`), immutable With* methods, versioned JSON `SpaceStore` (quarantine corrupt, atomic rename, semaphore, like `WorkspaceSetStore`), validation (name 1-80 trimmed, instructions <=8000, slug id). Tests: Harness.Workspace.Tests/Spaces.
- 87 Avatars and customisation: Presentation `AvatarSpec`/`AvatarPalette` (deterministic colour from subject id, initials derivation, SubjectKind User/Agent/Space, presence tone key); Native unified `AvatarView` (initials/emoji/icon, colour disc, optional presence dot, decorative with accessible name on owner row). Tests: Presentation.Tests/Avatars, Native.Tests/Avatars.
- 88 Muse-clean Cursor-logic UI: Presentation `SpaceListModel`/`SpaceRow` (active selection, create/select intents, workspace name join by id); Native `SpaceSwitcherView`; Web `Avatar.razor` + `SpaceSwitcher.razor` with token-only CSS (no hard-coded colours/timings; Phase 83 tokens). Tests: Presentation.Tests/Spaces, Native.Tests/Spaces, UI.Tests.
- 89 SOTA quality, verification and merge: warnings-as-errors build, format, targeted + architecture tests, web smoke/a11y where touched, CHANGELOG + version pin, Linear/Notion map, PR to main (Greptile skipped), merge only on green CI.

## Contracts (fixed for parallel lanes)
- Core Space lives in Harness.Workspace; Presentation never references Harness.Workspace for Avatar/SpaceRow DTOs (SpaceRow is a Presentation DTO joined by WorkspaceSetId string).
- Avatar colour keys are stable strings: `purple teal amber rose green blue orange slate`. Deterministic: FNV-1a hash of subject id mod 8. Initials: first letters of first two words, upper-case; single word = first two chars; empty = `?`.
- No new projects, no new NuGet packages, no invented vendor APIs. Source-generated JSON only (`JsonSerializerIsReflectionEnabledByDefault=false`).
- Every new file: XML doc comments, nullable clean, `ConfigureAwait(false)` in library awaits, file-level pragma only with SUP ledger row.
