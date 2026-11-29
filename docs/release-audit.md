# Release audit (Wave 1, 2026-11-28)

Status: Recorded 2026-11-28 — release health, desktop + mobile gaps with severity; see Gap list.


Evidence commands (run in a clean `origin/main` worktree; HEAD `ac1236c5`):

- `gh release list --limit 10`
- `gh release view v0.20.28`, `gh release view v0.20.27`
- `gh release view v0.20.26 v0.20.0 v0.20.0-rc.1 v0.19.1` (asset spot-check)
- `gh run list --workflow desktop-release.yml --limit 6`, `gh run list --workflow ci.yml --limit 6`
- `gh run view 46189431755 --json jobs`, `gh run view 46178991262 --json jobs`
- Headers: `.github/workflows/release.yml:1-60`, `.github/workflows/desktop-release.yml:1-63`

## Release table

| Tag | Date (created) | Published? | Notes? | Desktop assets attached? | Mobile attempted? |
|---|---|---|---|---|---|
| v0.20.28 (Latest) | 2026-11-28 | Yes (2026-11-28T22:39:58Z) | Yes (`### Fixed`, PR #48 catalogue copy) | Yes — all 6 (`-linux-x64.tar.gz/.deb`, `-win-x64.zip/-Setup.exe`, `-osx-arm64.zip/.dmg`) + images, SBOM, both SHA256SUMS (11 assets) | No |
| v0.20.27 | 2026-11-28 | No (draft) | Yes (`### Fixed`, PR #47 stderr duplication) | No — images + SBOM + SHA256SUMS-images only (4 assets) | No |
| v0.20.26 | 2026-11-28 | No (draft) | (not inspected; draft) | No — images + SBOM + SHA256SUMS-images only | No |
| v0.20.0 | 2026-11-19 | Yes | Yes (CHANGELOG-sourced per workflow) | Yes — full set (11 assets) | No |
| v0.20.0-rc.1 | 2026-11-19 | Yes (prerelease) | Yes | Yes — full set (11 assets) | No |
| v0.19.1 | 2026-11-18 | Yes | (not inspected) | No — images + SBOM + SHA256SUMS-images only, no SHA256SUMS-desktop | No |
| preview-0.17.0-rc1 | 2026-11-16 | Yes (prerelease, unsigned preview) | (not inspected) | (not inspected) | No |
| v0.17.0 | 2026-11-16 | Yes | (not inspected) | (not inspected) | No |
| v0.16.0-test.1 | 2026-11-15 | No (draft, unsigned Windows test) | (not inspected) | Partial (Windows test build) | No |
| v0.16.1 | 2026-11-07 | Yes | (not inspected) | (not inspected) | No |

Mobile attempted anywhere: **No**. No mobile workflow exists (`.github/workflows/` holds only `ci.yml`, `codeql.yml`, `desktop-release.yml`, `release.yml`, `scorecard.yml`); no release carries a mobile artifact. Roadmap mobile heads (v0.10.0 Phase 24, v0.13.0 Phase 43) are unbuilt.

## CI / release workflow health

- `ci.yml`: 6/6 latest runs green (`46197144077`, `46197122287`, `46191545500`, `46191521512`, `46189431798`, `46189329011`).
- `desktop-release.yml`: 4 green / 2 failed in the last 6. Both failures (`46189431755`, `46178991262`, tag pushes of v0.20.26/v0.20.27 era) failed in the `package (win-x64)` leg; `attach desktop packages and publish` was skipped. The two same-day drafts v0.20.26/v0.20.27 carry images only (no desktop files), consistent with tag builds whose desktop legs never completed. Latest run `46197144082` (v0.20.28) is green with the full 11-asset published release.

## Release procedure (from workflow headers)

- A pushed tag `v*` triggers both `release.yml` and `desktop-release.yml`.
- `release.yml` is the ONLY creator: it validates the tag (equals `VersionPrefix`, sits on `main`), extracts the matching `CHANGELOG.md` section as notes, and creates the GitHub Release always as a DRAFT. Its `artifacts` job builds both images reproducibly, generates the SBOM, and attests provenance + SBOM (needs `id-token: write`, `attestations: write`, rootful podman, network to attestation services). Only credential is the job `GITHUB_TOKEN`.
- `desktop-release.yml` never creates a release: on `v*` it builds the six desktop files (linux-x64 tarball + .deb, win-x64 zip + Inno Setup exe, osx-arm64 zip + .dmg), verifies them, writes `SHA256SUMS-desktop`, waits up to 15 min for the draft and up to 150 min for the images/SBOM, attaches all seven files, then publishes (`--latest`, or `--prerelease` for suffix tags). Notes are never changed; the release stays a hidden draft until everything is present. `workflow_dispatch` builds artifacts only, touches no release.
- Signing/provisioning needs: Windows installer is NOT signed (per-machine install, SmartScreen warns); macOS is ad-hoc signed only (`codesign --sign -`, no Developer ID, no notarization — Gatekeeper unidentified-developer prompt); Linux is unsigned. Every leg needs a private-plugin credential (`SUBSTRATE_DEPLOY_KEY` SSH deploy key preferred, or `SUBMODULE_TOKEN`); without one, tag builds and rehearsals fail. Runners: ubuntu-24.04, windows-2025, macos-26. Desktop packages deliberately exclude omp and Bun (separate installs).

## Gap list (severitized)

- **GAP-1 [High] Windows packaging leg failed twice in a row, blocking publication.** `package (win-x64)` failed on runs `46189431755` and `46178991262`; the publish job skipped both times. Evidence: `gh run view <id> --json jobs` shows `package (win-x64) failure` / `attach desktop packages and publish skipped`. The v0.20.26/v0.20.27 drafts (images only, no desktop files) are the visible fallout. Root cause of the win-x64 failure is not established in this audit.
- **GAP-2 [High] Installers ship unsigned / unnotarized.** Windows: no signature (SmartScreen warning). macOS: ad-hoc signature only, no notarization (Gatekeeper blocks). Linux: unsigned. Evidence: `desktop-release.yml:25-27` states this outright. User-trust and enterprise-deploy impact on every published release including v0.20.28.
- **GAP-3 [Medium] Stale drafts pile up with no cleanup rule.** v0.20.26 and v0.20.27 remain drafts after v0.20.28 published; v0.16.0-test.1 is also still a draft. Evidence: `gh release list --limit 10` shows three drafts. No workflow step deletes or reconciles superseded drafts.
- **GAP-4 [Medium] v0.19.1 published with no desktop assets.** The public v0.19.1 release carries only images + SBOM + SHA256SUMS-images — no installers, no SHA256SUMS-desktop. Evidence: `gh release view v0.19.1 | grep ^asset`. Either the desktop legs never ran for that tag or a partial release was published.
- **GAP-5 [Medium] Mobile never attempted.** No mobile workflow, no mobile artifacts in any release; roadmap Phases 24/43 unbuilt. Evidence: `ls .github/workflows/` (five files, none mobile); asset lists above. Any milestone claiming mobile delivery has no release vehicle.
- **GAP-6 [Low] Image attestation path untested.** `release.yml:6-9` header: "NOT EXECUTED: no tag has been pushed since these steps were added; the attestation path is untested." v0.20.x tags have since run green, but this audit did not verify an attestation exists — needs a follow-up check, not assumed fixed.
- **GAP-7 [Low] Private-plugin credential is a single point of failure for tag builds.** Any `v*` push fails every desktop leg without `SUBSTRATE_DEPLOY_KEY`/`SUBMODULE_TOKEN`. Evidence: `desktop-release.yml:29-31`. No fallback or pre-tag credential check is documented.
