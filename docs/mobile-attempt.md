# Wave mobile packaging attempt

Status: Recorded 2026-11-28 — Android debug-signed APK built and verified; iOS blocked (no in-repo head project, needs Mac/Xcode plus Apple signing). See gap list at the end.

Date: 2026-11-28. Host: Linux x64 (Ubuntu 24.04), this repo's checkout host.
Worktree: fresh `wave/mobile-attempt` from `origin/main` (`ac1236c5`), created with
`git worktree add /root/src/worktrees/wave-mobile -b wave/mobile-attempt origin/main`.
No product code changes, no workflow edits. Only this file is committed.

Read first: `.github/workflows/ci.yml` (`android` job), `scripts/ci/install-android-sdk.sh`,
`apps/Autonogrammer.Android/` project, `.github/workflows/desktop-release.yml` (packaging
pattern), `docs/runbooks/android-ios-terminals.md`, `.planning/phases/24-ios-android-heads/`.

## Android — APK produced (debug-signed, not release-signed)

### Steps run (exact commands, in order, in the worktree)

1. `export ANDROID_HOME=/root/Android/Sdk ANDROID_SDK_ROOT=/root/Android/Sdk`
   (The host already had a full SDK at `/root/Android/Sdk` with `platforms/android-36`
   and `build-tools/36.0.0`; the script's fast path applied, so nothing was downloaded.)
2. `bash scripts/ci/install-android-sdk.sh` — exit 0:
   `Android platform 36 and build-tools 36.0.0 are present at /root/Android/Sdk`.
3. `dotnet workload list` — no workloads installed.
4. `dotnet workload list | grep -qi android || dotnet workload install android` (the CI line,
   verbatim) — FAILED first: `Workload installation failed: Workload ID android is not recognized.`
   (exit 1). Cause: this host's SDK 10.0.402 copy had only `workloadsets/` manifests, so the
   `android` workload ID was unknown. This is a host-state gap, not a repo gap: CI runners get
   manifests via `actions/setup-dotnet`.
5. `dotnet workload update` — exit 0 (installed mono-toolchain manifests 10.0.115, workload
   band moved to 10.0.404). Afterwards `dotnet workload search` lists `android` as
   `.NET SDK Workload for building Android applications.`
6. Re-ran the CI line `dotnet workload list | grep -qi android || dotnet workload install android`
   — exit 0: `Successfully installed workload(s) android.` (`android 36.1.118/10.0.100`).
7. `dotnet restore apps/Autonogrammer.Android/Autonogrammer.Android.csproj --locked-mode` — exit 0.
8. `dotnet build apps/Autonogrammer.Android/Autonogrammer.Android.csproj -c Release --no-restore -warnaserror`
   (the CI build line, verbatim) — exit 0: `Build succeeded. 0 Warning(s) 0 Error(s)`, 7m49s.
9. `dotnet publish apps/Autonogrammer.Android/Autonogrammer.Android.csproj -c Release --no-restore -o /tmp/android-publish`
   — exit 0. No signing flags passed and none invented; .NET for Android signed the output
   with its auto-generated debug keystore (`~/.local/share/Xamarin/Mono for Android/debug.keystore`,
   created on first use).

### Outcome

Artifact (host-local, NOT committed): `/tmp/android-publish/com.swcstudiospace.autonogrammer-Signed.apk`,
40.4 MiB (41 MiB on disk). Also produced alongside: `com.swcstudiospace.autonogrammer.aab` (40.3 MiB,
unsigned bundle) and `com.swcstudiospace.autonogrammer-Signed.aab` (40.4 MiB).
`build-tools/36.0.0/apksigner verify` — exit 0, `Signer #1 certificate DN: CN=Android Debug, O=Android, C=US`.

Meaning: an installable-on-device/emulator APK exists, but it is DEBUG-signed. It is NOT a
release artifact: Play Store upload and production distribution require a release keystore.

### What unblocks a real release APK/AAB (owner decisions + secrets)

1. Owner decision: where the release keystore lives and who holds it (new keystore vs the existing
   app-signing key already registered for this app, if any; Play App Signing enrollment or not).
2. CI secrets (never in the repo): `ANDROID_KEYSTORE_BASE64` (or a keystore file secret),
   `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD`, passed as
   `/p:AndroidKeyStore=true /p:AndroidSigningKeyStore=<path> /p:AndroidSigningKeyAlias=…`
   MSBuild properties, or the equivalent `AndroidSigningKeyStore` environment wiring.
3. Owner decision: version-code scheme (`ApplicationVersion`) bump rule per release, mirroring
   the `check-release-version.sh` tag rule desktop uses.

### Future release-job sketch (no workflow edits made)

New `mobile-release.yml` (or an `android` leg in `desktop-release.yml` style): runner
`ubuntu-24.04`; steps `setup-dotnet` (global.json) → `install-pinned-sdk.sh` →
`install-android-sdk.sh` → workload install (the CI `grep || install` line; add
`dotnet workload update` first for bare hosts) → locked restore of the Android head →
`dotnet publish -c Release -f net10.0-android36.0` with the keystore secrets above →
`apksigner verify --print-certs` gate → upload APK + AAB as workflow artifacts, then attach to
the draft release that `release.yml` creates (same handoff desktop-release uses). Debug-signed
local rehearsal stays possible with zero secrets, exactly as run here.

## iOS — BLOCKED (no head project; needs Mac channel)

### What was checked (runnable on Linux)

- Repo-wide search for `*ios*`/`*maccatalyst*` file names and `net10.0-ios` targets: NO iOS head
  project exists (only incidental substring hits, e.g. `McpStdioServerOptions`). Confirmed by
  the repo's own records: Phase 24 summary — "no iOS head project exists yet … creating it is an
  open item"; `docs/runbooks/android-ios-terminals.md` — "No iOS head project exists yet".
- Repo-stated requirements: `ci.yml` line 248 comment — "iOS and Mac Catalyst need macOS and Xcode";
  runbook — iOS build, UIAccessibility inspection, code signing and device runs are "Mac-channel
  items under XP-11 and human-gated"; Phase 24 criteria 1–3 (iOS build on iOS/iPadOS 26,
  accessibility dump, signing/device runs) all BLOCKED on the Mac channel.
- Nothing further is runnable here without inventing product code: scaffolding an iOS head would
  be a product change, out of scope for this lane, and `net10.0-ios` cannot compile on Linux
  regardless (needs Xcode SDKs).

### Exact blockers

1. Engineering work (not this lane): create the iOS head project (Avalonia iOS head over
   `src/Autonogrammer.Native.Views`, mirroring `apps/Autonogrammer.Android`).
2. Mac runner with Xcode (GitHub-hosted `macos-26`, as desktop-release already uses) — infra.
3. Apple signing: Developer ID / App Store Connect credentials, provisioning profile, and
   TestFlight/upload credentials as CI secrets — owner decision + secrets.
4. Human-gated device runs per XP-11 (UIAccessibility dump, device install) — owner, Mac channel.

### Future release-job sketch (no workflow edits made)

New `mobile-release.yml` iOS leg on `macos-26`: `setup-dotnet` → `dotnet workload install ios`
→ locked restore of the future iOS head → `dotnet publish -f net10.0-ios -c Release`
with signing identity + provisioning profile from secrets (import via `security import`, or
`dotnet` codesign properties) → verify `.ipa` → TestFlight upload (`altool`/`notarytool` with
App Store Connect API key secret) → attach notes to the draft release. See desktop-release.yml
`osx-arm64` leg for the runner/secret-handling pattern to mirror (ad-hoc `codesign -s -` there
is explicitly NOT a model for iOS: Gatekeeper/Distribution requires a real identity).

## Refs

SPE-40477. Prior state: `.planning/phases/24-ios-android-heads/24-SUMMARY.md`,
`docs/runbooks/android-ios-terminals.md`.
