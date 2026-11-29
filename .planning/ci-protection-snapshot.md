# CI Protection Snapshot (2026-11-28)

Source of record: `.github/workflows/ci.yml` (workflow `ci`, 330 lines) + `git log`
evidence below. No branch protection is configured, so there are no
GitHub-enforced required checks; the "required" set is the merge-relevant
`ci` jobs by convention (PR template checklist, `.github/PULL_REQUEST_TEMPLATE.md:23`).

## Default branch

- `main` — evidence: `git remote show origin` → `HEAD branch: main`.

## Branch protection

- NONE — evidence: `gh api repos/{owner}/{repo}/branches/main/protection`
  → `404 {"message":"Branch not protected"}` (2026-11-28).
- Consequence: required checks are conventional, not API-enforced. Do not
  claim any check is GitHub-required.

## Merge-relevant jobs in `ci.yml` (exact check names)

| Check (as reported) | `ci.yml` ref | Trigger |
|---|---|---|
| `build-test` | `:34`, `runs-on: ubuntu-24.04`, same-repo PRs only (`:38`) | `push` + `pull_request` |
| `android` | `:250`, `needs: build-test` | `push` + `pull_request` (same-repo only, `:254`) |
| `desktop (linux)` | `:295-311`, `name: desktop (${{ matrix.name }})`, `os: ubuntu-24.04` | `push` + `pull_request` (same-repo only, `:300`) |
| `desktop (windows)` | same job, `os: windows-2025` | same |
| `desktop (macos)` | same job, `os: macos-26` | same |
| `image-scan` | `:223-224`, `needs: build-test`, `if: github.event_name == 'push'` | push only — post-merge, NOT a PR check |

Explicitly NOT required checks (scheduled/manual only, never on PRs):

- `codeql` — `.github/workflows/codeql.yml:1-3`: "Manual runs and a weekly
  schedule only; it is not a required check." (`workflow_dispatch` + cron).
- `scorecard` — `.github/workflows/scorecard.yml:1`, `on: workflow_dispatch` + cron.

## Merge method used by recent merges

- Merge commits (`--merge` style), NOT squash: each recent merge commit has
  two parents and a `Merge pull request #N from …` subject.
  - `050f53b8` (#44): parents `cf554ecf 14902a96` (2 parents).
  - `cf554ecf` (#43): parents `994f02b0 035ed876` (2 parents).
  - `994f02b0` (#42): 2 parents (same check).
- Evidence: `git show --no-patch --format="%H %P %s"` on the above;
  `git log --merges --oneline -5` lists #40–#44 all as `Merge pull request …`.

## Greptile status

- NOT a required check: no Greptile job/step in `ci.yml`, no Greptile config
  under `.github/`, no branch-protection required-checks list to put it on.
- Process role only: `.planning/PROJECT.md:68` — "Shipping goes through
  ultrathink-ship (PR + Greptile review to 5/5)." External reviewer step;
  per standing decision it may be skipped with the skip documented (see
  ambiguity register §3).

## PR #43 / #44 / #45 merge evidence (origin/main)

- #43 `docs(phases): Wave 2 verification refresh across 11 phases` — MERGED
  `2026-11-28T09:34:56Z` as `cf554ecf`; `git merge-base --is-ancestor
  cf554ecf origin/main` → true (on origin/main).
- #44 `chore(milestone): archive v0.16.0 (tech_debt, 28 residuals)` — MERGED
  `2026-11-28T11:45:48Z` as `050f53b8`; ancestor of origin/main → true.
- #45 `docs(phases): Wave 2 refresh leftovers (67/68/76)` — OPEN, unmerged
  (`headRefName: wave2b/verification-refresh-leftovers`, `mergeCommit: null`).
  Evidence: `gh pr view 45 --json number,title,state,baseRefName,headRefName,mergedAt,mergeCommit`.
