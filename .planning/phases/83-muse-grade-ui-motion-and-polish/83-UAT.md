# Phase 83 — UAT record

**Phase:** 83 Muse-grade UI: motion, polish and Muse-native features · **Milestone:** v0.18.0
**Version:** 0.20.38 · **Date:** 2026-11-30 · **Requirements:** SOTA-83-1..8
**Basis:** structural acceptance — the full gate in `83-VERIFICATION.md` (Linux solution build warnings-as-errors, full Native.Tests / UI.Tests / ArchitectureTests, Android head build, format), the Avalonia.Headless harness that renders the shared surfaces, and the contract tests named per item. This repo has no screenshot/pixel testing; no device or emulator run is claimed. Greptile skipped per standing policy; the PR merges only with all CI green.

| # | Behaviour a user can observe | Exercised by | Result |
|---|---|---|---|
| 1 | Panes, cards, selections and dialogs move on one consistent timing language on desktop, web and Android — no surface with its own hand-rolled speed | Motion token family + six-entry catalogue (PRs #54, #55, #56, #58); `MotionTokenTests`, `SurfaceMotionLiteralTests`, `CssContractTests` | pass |
| 2 | Switching the saved theme to Dark or System changes the whole app from the first frame, on desktop and now on Android; Light stays the fresh-install default | Desktop: `HeadSettings` application at window creation (PR #55). Android: `AndroidTheme` applied before `MainView` is built (this plan). Markup default pinned by `DefaultThemeTests` | pass (Android on-device confirmation carried as the human item below) |
| 3 | Text and controls stay readable in both themes | `ThemeContrastTests` (both variants, text and non-text minima) + `RenderedControlColourTests` in the full Native.Tests run | pass |
| 4 | An agent's presence is visible at a glance: avatar with a presence dot in the rail, and a breathing streaming indicator in the thread header while a response streams — each with a non-motion cue alongside | `AgentAvatar`, `StreamingIndicator` driven by `Session.State` (PR #56); presence/streaming tests in Native.Tests | pass |
| 5 | Loading shows designed skeletons, not blank surfaces, on the board and beyond | Generalised skeleton pattern + Shell loading state (PRs #55, #56); web skeleton pulse parity (PR #58) | pass |
| 6 | With animations removed in the OS (or reduced motion chosen), nothing animates: transitions are removed, pulses and stream fades never appear, and state changes are instant | `.reduced-motion` overrides for every catalogue entry; `ReducedMotionTests`, `HeadMotionTests`; web duration zeroes pinned by `CssContractTests` | pass |
| 7 | Keyboard focus is always immediately visible — the accent ring appears in the same frame as the focus change, never fades in late | `:focus-visible` catalogue rule (PR #56 fix); `KeyboardFocusTests`; web `FocusRingIsNeverAnimated` | pass |
| 8 | The Android app opens the same shared surfaces with the same tokens and motion as the desktop — no separate Android look | Android head build + signed APK; shared `MainView` headless smoke in Native.Tests; CI `android` job on the PR | pass |

## Human verification items

1. **Android on-device visual pass** — install the signed APK from the CI `android` job, place a `config/settings.json` with each `theme` value (`dark`, `system`, `light`) in the app state directory, and confirm the first frame follows it. Carried, not blocking: the Android head is an unconnected shell, the reader's file contract is the desktop store's (pinned by `DefaultThemeTests` cases), and the variant mapping is the desktop head's.

## Outcome

Accepted on the evidence above. Phase 83 is complete when this PR merges with CI green; SPE-41415 closes with it, and with it the Phase 83 parent (SPE-41410).
