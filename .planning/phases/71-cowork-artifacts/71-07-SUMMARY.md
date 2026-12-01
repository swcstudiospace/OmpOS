# Plan 71-07 SUMMARY: Artifact request metadata and durable grant storage

Status: partial — tasks 1-3 code and contract tests shipped 2026-12-01 on branch `residuals/dispatch-cowork-r19-r20-r22`; the runtime rollout gate (sender/receiver compatibility proof + `ForkAsync` preservation evidence) remains open per the plan's own halt condition (71-07-PLAN.md:37), so rollout claims are still withheld.

## What was checked (tree at c04095ba, 2026-11-21)

- `src/Autonogrammer.Cowork.Artifacts/Model/ArtifactVersionRecord.cs` still has exactly 9 positional parameters (ArtifactId, Number, Content, ContentSha256, ParentNumber, ParentContentSha256, Author, CreatedAt, ChangeNote) — no bounded origin/reason request metadata. Task 1's core artifact is absent.
- `src/Autonogrammer.Cowork.Artifacts/Model/` contains no `ArtifactGrantBinding.cs`, and `src/Autonogrammer.Cowork.Artifacts/` contains no `IArtifactGrantStore.cs`. The only grant binding is the internal wire `Grant` record in `ArtifactWireContract.cs:83` and the internal `ArtifactGrantBinding` used inside the Stores assembly (`FileArtifactStore.cs:118`, `PostgresArtifactStore.cs:148`) — no public, API-consumable, owner-scoped grant-store contract. Task 3's core artifact is absent.
- `PostgresArtifactStore.cs:17,343,365-377` still stores version permissions as `{"language":"..."}` / `[]` only (language), with no per-version origin/reason round-trip. Task 2's artifact is absent.
- Therefore none of the plan's three must-have truths can be claimed: requests do not survive create/update/store round-trips, and no atomic public grant store exists.

## Blockers (unchanged from the plan)

- Runtime rollout gate: undemonstrated sender/receiver compatibility for new permission metadata, and unproven `ForkAsync` preservation (71-07-PLAN.md:37). Rolling out per-version requests before compatible senders and receivers can silently lose them.
- AG-71-17 remains open until both scoped approvals are enforceable and independently verified (71-07-PLAN.md:78).

## Not run

- `ArtifactToolProviderTests`, `FileArtifactStoreTests`, `PostgresArtifactStoreTests` (plan `<verify>` commands) — not run, because the code they test does not exist in the tree. Running them would test pre-existing 71-03/71-05 behavior, not this plan.

## Shipped 2026-12-01 (this lane)

- Contract truth 1 (origin requests + change note survive create/update round trips): covered by `Origin_requests_and_change_note_round_trip` in both store suites, green.
- Contract truth 2 (owner isolation, immutable versions, metadata-only sync): pre-existing isolation tests plus `Grants_upsert_replace_and_delete_selected` (cross-account unaffected); sync surface untouched (71-13 owns it).
- Contract truth 3 (atomic public grant store; session grants never persisted): `IArtifactGrantStore.UpsertAsync` rejects `scope == "session"` (case-insensitive) in both stores; `Grants_reject_session_scope`, `Grants_upsert_replace_and_delete_selected`, `Grants_survive_reopen` all green on both stores.
- Suites: Stores.Tests 25/25; `dotnet format --verify-no-changes` clean. New tests run against run-owned disposable Postgres (r20 services).
- Still withheld: the runtime rollout gate (sender/receiver compatibility proof, `ForkAsync` preservation evidence) and any deployment. AG-71-17 stays open.
