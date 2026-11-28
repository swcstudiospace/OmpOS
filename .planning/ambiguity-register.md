# Ambiguity Register — Wave 5 Discovery (n1)

Scope is frozen per wave brief (no new milestones). Each item is RESOLVED
with `file:line` evidence, or HITL-OPEN with the exact question, options,
and recommendation. No invented facts.

## A1 — Outstanding repos/milestones/phases + order — HITL-OPEN

What is settled: issue authority is GSD files → Linear authoritative +
Notion mirror (`.planning/STATE.md:1157`); outstanding milestones stay
intact and nothing is closed/reordered without owner sign-off
(`.planning/STATE.md:1156`, owner decisions 2026-11-24, q3).
What discovery still owes: the proven outstanding set + proposed order
(Discovery lane output, not yet landed at time of writing).

- Question to ask: "Discovery proves the n1 outstanding set is {list from
  Discovery lane}. Confirm execution order: (a) discovery-proposed order,
  (b) your reordered list (specify), or (c) defer named items out of n1?"
- Options: (a) approve discovery order / (b) reorder with explicit list /
  (c) defer item(s).
- Recommendation: (a) — proceed in discovery-proven order; reordering needs
  owner sign-off anyway per STATE.md:1156.

## A2 — Touched-files/contracts scope — RESOLVED

- Quality bar scope is touched files only, plus the 25.1 register
  residuals (`.planning/STATE.md:1086`: "quality bar scope is touched files
  only, plus the 25.1 register residuals").
- Standing decision (wave brief): touched-files-only bar. Contracts in scope
  are only those the touched files change (OpenAPI break gate,
  `.github/workflows/ci.yml:103-108`, and version-bump gate, `:109-111`,
  fire only on PRs that touch contracts/versions).

## A3 — Green-CI definition + merge method + Greptile-skip record — RESOLVED

- Green CI = `build-test` + `android` + `desktop (linux|windows|macos)`
  green on the PR; `image-scan` is push-only and runs post-merge
  (`.github/workflows/ci.yml:34,223-224,250,295-311`; details in
  `.planning/ci-protection-snapshot.md`).
- Merge method = merge commits, not squash (evidence: `050f53b8`,
  `cf554ecf` each have 2 parents; `git log --merges` subjects).
- Greptile is not a required check (no job/step in `ci.yml`, no config in
  `.github/`, no branch protection). Standing decision (wave brief): merge
  on green required CI with the Greptile skip documented — record the skip
  in the PR body ("Greptile review skipped: {reason}", reviewer + date) so
  the merge commit message or PR record carries it.

## A4 — Concrete production-grade gates per codebase — RESOLVED

The gates are the `build-test` steps in `.github/workflows/ci.yml:70-218`
(no separate per-codebase gate file exists):

- Restore/build: `--locked-mode` restore (`:70`), `dotnet build -warnaserror`
  (`:71`), Android head build (`:270,290`), Avalonia publish (`:322-326`).
- Hygiene: `dotnet format --verify-no-changes` (`:76`); PR template gate
  `./bootstrap.sh` exits 0 (`.github/PULL_REQUEST_TEMPLATE.md:23`).
- Supply chain: vulnerable-packages parse-gate (`:77-80`, Android `:271-274`),
  gitleaks secret scan (`:81-83`), licence checks (`:99-100`), SBOM freshness
  (`:101-102`).
- Contracts/versioning (PRs only): OpenAPI breaking-change gate (`:103-108`),
  version-bump + CHANGELOG gate (`:109-111`).
- Tests: `dotnet test --max-parallel-test-modules 2` with TRX + Cobertura
  (`:154`), Python CI/legal unit tests (`:114`), Node web-script tests
  (`:115-119`), browser smoke + axe-core + payload budget with evidence
  upload and hard gate (`:120-138,210-218`).
- Infra: compose validate + backend boot/wait/teardown (`:165-209`).
- Post-merge: `image-scan` trivy build+scan on push (`:223-245`).
- `codeql`/`scorecard` are weekly/manual and explicitly not gates
  (`.github/workflows/codeql.yml:1-3`, `scorecard.yml:1`).

## A5 — HITL ownership/timeout + tracker write direction — PARTIALLY OPEN

- Tracker write direction — RESOLVED: GSD planning files
  (`.planning/ROADMAP.md` + `STATE.md`) drive idempotent Linear
  Issues/Sub-Issues + Notion mirror (`.planning/STATE.md:1156-1157`).
  Linear authoritative, Notion synced view (standing decision, wave brief).
- HITL ownership/timeout — HITL-OPEN: no repo evidence sets who must answer
  blocking questions or how long a question may pend before a non-blocking
  default applies (`.planning/config.json` sets
  `workflow.human_verify_mode: end-of-phase` and `discuss_mode: skip`, but no
  owner or timeout).
  - Question to ask: "Who owns HITL answers for n1 (single owner vs lane
    leads own their lane, Main escalates), and what timeout applies before a
    documented non-blocking default kicks in — 24h, 48h, or block
    indefinitely?"
  - Options: (a) Main owns triage, 24h timeout then non-blocking default /
    (b) lane leads own their lane, Main escalates only / (c) owner-only
    answers, no timeout (work blocks).
  - Recommendation: (a) — consistent with the standing
    continue-independent-on-blocks decision (wave brief).

## Standing decisions (settled, recorded here, not re-asked)

1. Linear authoritative / Notion synced view (STATE.md:1156-1157).
2. Merge on green required CI with Greptile skip documented (§A3).
3. Continue-independent on blocks (wave brief; §A5 rec).
4. Touched-files-only bar (STATE.md:1086; §A2).
