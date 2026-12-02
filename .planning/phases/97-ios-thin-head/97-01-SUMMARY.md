# Phase 97 SUMMARY (SPE-42965)
apps/Autonogrammer.iOS scaffold mirroring Android (net10.0-ios, Avalonia.iOS 12.1.4, shared MainView, theme/motion readers), slnx only, CI macos ios job (build-only). Not built locally (no iOS workload) - mac CI is the proof; first restore generates its lock file (job comment).
CI iteration: workload set pinned 10.0.100 + Xcode 26.0 (runner lacks Xcode 27.2); MtouchLink=None keeps PublishTrimmed=true without trimming shared bindings.
