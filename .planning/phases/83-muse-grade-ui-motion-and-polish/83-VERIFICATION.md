---
phase: 83-muse-grade-ui-motion-and-polish
verified: 2026-11-30T05:32:49Z
status: passed
score: "SOTA-83-1..8 verified against evidence; one human-verification item carried"
covered_files:
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-CONTEXT.md"
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-01-PLAN.md"
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-02-PLAN.md"
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-03-PLAN.md"
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-04-PLAN.md"
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-05-PLAN.md"
  - ".planning/phases/83-muse-grade-ui-motion-and-polish/83-UAT.md"
human_verification:
  - "Android on-device visual pass: install the signed APK, save each theme preference, confirm the first frame follows it."
---

# Phase 83 — Verification (83-05)

*Evidence first, then verdict (ADR-0002). Verified on branch `phase83/verification-android` (the 83-05 head), SDK 10.0.402, Release configuration. No live device, emulator or screen-reader run is claimed: the Android head is an unconnected shell and this repo has no screenshot/pixel testing, so visual verification is structural — the Avalonia.Headless harness plus contract tests — exactly as the phase context records.*

*Status: passed — the full gate is green, SOTA-83-1..8 are traced to evidence below, and one human-verification item is carried (Android on-device visual pass).*

## What 83-05 changed

- **Android theme activation** (the item 83-02 deferred here): the Android head now honours the saved `ThemePreference`. New `apps/Autonogrammer.Android/AndroidTheme.cs` reads the `theme` member of the settings file (`config/settings.json` under the state directory; `system`/`light`/`dark`, case-insensitive, 64 KB bound — the desktop store's format and limits) and maps it to the Avalonia variant with the desktop head's mapping (`HeadSettings.VariantOf`: System is the platform's own variant). `AutonogrammerAndroidApp` applies it before the shared `MainView` is built, so the first frame already carries it. A file that is absent or cannot be used gives Light — the desktop fallback — and the application markup of both heads still requests Light before any setting is read (OQ-94, pinned by `DefaultThemeTests.TheApplicationsRequestLight`, which passes unchanged). No Android fork of the token or catalogue code: the head consumes the same merged `AutonogrammerTokens.axaml`, `AutonogrammerControls.axaml` and `MotionStyles.axaml` as the desktop.
- One pre-existing format deviation in the same file was corrected (import ordering in `AutonogrammerAndroidApp.axaml.cs`, untouched by the theme change; the Android project is outside the Linux solution filter CI format-checks). The project now verifies format-clean.
- This record, the UAT record (`83-UAT.md`) with the SOTA-83-1..8 trace below, and the 0.20.38 version pin.

## Full gate

| Check | Command | Result |
|---|---|---|
| restore | `dotnet restore Autonogrammer.Linux.slnf --locked-mode` | exit 0 |
| build | `dotnet build Autonogrammer.Linux.slnf -c Release --no-restore -warnaserror` | exit 0 — Build succeeded, 0 warnings, 0 errors (121 projects) |
| Native.Tests (full) | `dotnet test tests/Autonogrammer.Native.Tests -c Release --no-build` | exit 0 — 2,382 total, 2,377 passed, 5 skipped, 0 failed |
| UI.Tests (full) | `dotnet test tests/Autonogrammer.UI.Tests -c Release --no-build` | exit 0 — 888 total, 888 passed, 0 skipped, 0 failed |
| ArchitectureTests (full) | `dotnet test tests/Autonogrammer.ArchitectureTests -c Release --no-build` | exit 0 — 125 total, 125 passed, 0 failed (incl. `HeadMotionTests`) |
| Android head build | `dotnet build apps/Autonogrammer.Android/Autonogrammer.Android.csproj -c Release` | exit 0 — Build succeeded, 0 warnings, 0 errors; signed APK produced (`com.swcstudiospace.autonogrammer-Signed.apk`) |
| format (Android project) | `dotnet format apps/Autonogrammer.Android/Autonogrammer.Android.csproj --verify-no-changes` | exit 0 |
| format (Linux solution) | `dotnet format Autonogrammer.Linux.slnf --verify-no-changes --no-restore` | exit 0 |

The PR's CI re-runs this gate plus the dedicated `android` job; the merge waits for all of it green (Greptile skipped per standing policy).

## Hard-coded-literal scan (SOTA-83-1)

- Pinned by test: `SurfaceMotionLiteralTests` (Native.Tests) — no migrated surface (Kanban, Composer, AgentPanel markup and code-behind) names a duration, delay or easing literal or builds a timing from a `TimeSpan` literal; `MotionTokenTests` pin the token values themselves; `CssContractTests` (UI.Tests) pin the web side, including the token-only timing scan from 83-04. All pass in the full suites above.
- Manual sweep at this head (83-05): `grep` for `(Duration|Delay|Easing)="<literal>"` across all of `src/Autonogrammer.Native.Views` outside `Themes/` returns **zero** hits — the only timing literals in the views assembly are the token definitions and the catalogue's token references. `TimeSpan.From*` literals elsewhere in the views code are functional timers (poll, debounce, clock intervals in Sessions/Completion/Account/Cloud), not animation timings, and none sits on a migrated surface.

## Accessibility pass

- **Contrast, both variants:** `ThemeContrastTests` — every classified text pair meets the text minimum and every non-text pair the non-text minimum in **both** Light and Dark, each variant defines exactly the classified roles, and every exclusion names its pair with a reason; `RenderedControlColourTests` cover the rendered controls. Pass in the full Native.Tests run.
- **Focus visibility:** `KeyboardFocusTests` — keyboard-focused shared controls show the AccentPurple ring; the 83-03 fix is part of the catalogue: while a `motion-selection` control is `:focus-visible`, its `BorderBrush` transition is removed, so the ring lands in the same frame as the focus change and is never interpolated. On the web, `CssContractTests.FocusRingIsNeverAnimated` pins the same rule. Pass.
- **Reduced-motion absoluteness:** every catalogue class in `MotionStyles.axaml` has a `.reduced-motion` override in the same file that empties its transitions (contract-pinned); the one keyframe entry (`motion-stream`) and the pulses are only ever added while motion is full, so under reduced motion they are absent, not merely paused. `ReducedMotionTests` and `HeadMotionTests` (architecture: no head builds `MainView` without a `MotionPreference`; every head transition has its override) pass. The Android head reads the OS "Remove animations" setting (`AndroidMotion`), the desktop resolves the saved/OS preference, and the web zeroes every catalogue duration under `prefers-reduced-motion` or the Settings choice.

## Android check (SOTA-83-8)

- The Android head builds clean (above) and produces the signed APK; the PR's CI `android` job rebuilds it from scratch.
- Headless smoke: the surface the Android head hosts is the shared `MainView` from `Autonogrammer.Native.Views`; the Native.Tests headless harness (`ShellHarness` and the per-surface fixtures) constructs and renders it — including under reduced motion (`ReducedMotionTests`) — and the full suite passes. The Android application itself cannot be referenced by the net10.0 test projects (it targets `net10.0-android36.0`), which is why its own gate is the build plus the shared-surface smoke; this is the arrangement the architecture suite documents.
- Theme activation on Android is verified structurally (the reader's contract mirrors `DefaultThemeTests`' file cases; the markup default is pinned by that same test) and by the build. The on-device visual pass is the carried human item, not a claim made here.

## 60fps / degrade note (SOTA-83-7)

By construction, not by measurement — the repo has no frame-rate instrumentation, and none is claimed. The catalogue animates only `Opacity`, `RenderTransform` and brush properties (compositor-friendly, no re-layout), with token durations of 100/200/320 ms; the two pulses are opacity keyframes at 1.6 s and 1.2 s. The one layout-affecting entry, `motion-expand` (`Height`), is applied by no surface (83-03 deviation, recorded on PR #56), so nothing animated shifts layout. Motion never blocks input: transitions interpolate properties a surface already changes; no animation gates a command. The degrade path is the reduced-motion system itself: under a reduced preference every catalogue transition is removed and state changes apply instantly (fade/instant degrade), and the keyframe classes are never added. A hardware frame-rate profile remains available as future work if a surface ever animates more than this catalogue allows.

## Requirement trace

| Req | Verdict | Evidence |
|---|---|---|
| SOTA-83-1 | met | Motion token family in both variant dictionaries (`AutonogrammerTokens.axaml`, identical values Light/Dark) — PR #54; literal scan above; `MotionTokenTests`, `SurfaceMotionLiteralTests` pass |
| SOTA-83-2 | met | Six-entry catalogue in `MotionStyles.axaml` (pane, selection, card, expand, dialog, stream), consumed by Shell (83-02, PR #55), Kanban/Composer/AgentPanel (83-03, PR #56); catalogue contract tests pass |
| SOTA-83-3 | met | Desktop `RequestedThemeVariant` comes from `HeadSettings.VariantOf(head.Settings.Theme)` (PR #55); markup Light is the pre-settings default on both heads (`DefaultThemeTests`); contrast parity per the accessibility pass |
| SOTA-83-4 | met | `AgentAvatar` with presence dots and `StreamingIndicator` driven by `Session.State` (PR #56), zero layout shift, each motion cue paired with its word/glyph; presence tests pass in Native.Tests |
| SOTA-83-5 | met | Skeleton pattern generalised into `AutonogrammerControls.axaml` (PR #56); designed Loading state on the Shell (PR #55); web skeleton pulse parity (PR #58) |
| SOTA-83-6 | met | Web tokens as CSS custom properties at the desktop values incl. the motion family (PR #58); `CssContractTests` (36 tests incl. parity, reduced-motion zeroes, focus rule, token-only timings) pass in UI.Tests |
| SOTA-83-7 | met | Accessibility pass + 60fps/degrade note above; `ReducedMotionTests`, `HeadMotionTests` pass |
| SOTA-83-8 | met | Android check above: shared surfaces, no fork, builds locally and in the CI `android` job; theme activation added by this plan |
