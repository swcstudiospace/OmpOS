# Plugin Roster — Wave 1 (Refs SPE-40480)

Status: Recorded 2026-11-28 — per-plugin pin/load/proof table; realm verified loadable, pstack and token-optimisation have no load path.


Worktree HEAD: `ac1236c5` (origin/main, 2026-11-28).
Loader catalog for all entries below (unless noted):
`src/Autonogrammer.Harness.AgentLoop/Plugins/OmpPluginCatalog.cs`.
No `PluginLoadAudit` file exists at HEAD; every claim verified against the
worktree tree. Fresh `git submodule status` shows all four submodules
uninitialized (`-` prefix), so submodule *contents* are NOT-FOUND locally;
pins are from `git ls-tree HEAD plugins/`.

## Ultrathink (prompt planner)

- Pin/source: submodule `plugins/claude-ultrathink` →
  `https://github.com/swcstudiospace/ultrathink.git` (branch `main`) @
  `71101ed069a66b3862fa5da5b01995a60c2160c2`.
- Load path: `OmpPluginCatalog.cs:27` descriptor (`Id = UltrathinkId`, `:29`;
  `RelativeDirectory = "claude-ultrathink"`, `:32`;
  `SubmoduleName = "claude-ultrathink"`, `:34`; `Required = true`).
  Expected commands (`:36-46`): `ultrathink-quick/-skip/-off/-on/-track/-status/-ui/-swarm`.
- Gap: contents NOT-FOUND in fresh worktree; run
  `git submodule update --init --recursive plugins/claude-ultrathink`
  (public, no token needed) before verifying entry points.

## Substrate (session substrate)

- Pin/source: submodule `plugins/agent-substrate` →
  `https://github.com/swcstudiospace/substrate.git` (branch `main`) @
  `70da6d80109eaea1dfdf3c55dff8847e090b46d4`. Private repo.
- Load path: `OmpPluginCatalog.cs:70` descriptor (`Id = SubstrateId`, `:72`;
  `RelativeDirectory = "agent-substrate/packages/projector/omp"`, `:75`;
  `EntryRelativePaths = ["substrate-status.ts", "substrate-skills.ts"]`, `:76`;
  `SubmoduleName = "agent-substrate"`, `:78`; `Required = false`).
  Expected commands: `["substrate"]`.
- Gap: private + uninitialized; CI (`ci.yml`, `desktop-release.yml`) checks it
  out only when `SUBMODULE_TOKEN`/`SUBSTRATE_DEPLOY_*` secrets are set,
  otherwise the plugin reports Unavailable. Same local init command as above
  with an authenticated token.

## Swarm (subagent orchestrator)

- Pin/source: submodule `plugins/agent-swarm` →
  `https://github.com/swcstudiospace/swarm.git` (branch `main`) @
  `59f12c8d3a28265652ab0e64e52bb153b55157b1`.
- Load path: `OmpPluginCatalog.cs:48` descriptor (`Id = SwarmId`, `:50`;
  `RelativeDirectory = "agent-swarm/omp"`, `:53`;
  `SubmoduleName = "agent-swarm"`, `:55`; `Required = true`).
  Expected commands (`:57`): `["swarm"]`. Expected tools (`:58-67`):
  `swarm_status/_assignment/_plan/_ingest/_transition/_gate/_catalog/_tool_call`.
- Gap: contents NOT-FOUND in fresh worktree; public, init with
  `git submodule update --init --recursive plugins/agent-swarm`.

## Realm (execution sandbox)

- Pin/source: submodule `plugins/agent-realm` →
  `https://github.com/swcstudiospace/realm.git` (branch `main`) @
  `f28a3acc319d9805c2d2487c05d12a075a2c8ad7`.
- Load path: `OmpPluginCatalog.cs:92` descriptor (`Id = RealmId`, `:94`;
  `RelativeDirectory = "agent-realm"`, `:97`;
  `SubmoduleName = "agent-realm"`, `:99`; `Required = false`).
  Expected commands (`:100`): `["realm-retry"]`. Expected tools (`:101`):
  `exec`, `read`, `write`, `list`, `status`.
- Gap: contents NOT-FOUND in fresh worktree; public, init with
  `git submodule update --init --recursive plugins/agent-realm`.

## GSD-Core (workflow engine)

- Pin/source: in-tree `plugins/gsd-core-omp/` (tracked tree
  `67bd592772aed32b52fc14526ad2b485aee7c96d`), no submodule.
- Load path: `OmpPluginCatalog.cs:82` descriptor (`Id = GsdId`, `:84`;
  `RelativeDirectory = "gsd-core-omp"`, `:87`; no `SubmoduleName`;
  `OptionalFixCommand = "git restore plugins/gsd-core-omp"`, `:89`;
  `Required = false`). Expected commands (`:90`): `["gsd-core"]`.
- Package: `plugins/gsd-core-omp/package.json` — `gsd-core-omp` 0.1.0,
  `omp`/`pi` extensions `["./src/index.ts"]`; helpers
  `src/gsd-home.mjs`, `src/steer-inbox.mjs`, `src/connection-report.mjs`;
  `bin/gsd-omp-probe.mjs`, `bin/gsd-omp-link.mjs`
  (`probe` / `link-agents` npm scripts); `agents/` holds only `.gitkeep`.
- Gap: none structural. Health is self-reported via
  `node bin/gsd-omp-probe.mjs --json`; agent linkage into the task tool
  depends on `link-agents` having been run (verify `agents/` is populated
  in deployed bundles — `scripts/release/bundle-plugins.sh`).

## pstack

- Pin/source: NONE — no directory, no submodule, no `package.json` at HEAD.
- Load path: NOT-FOUND — no entry in `OmpPluginCatalog.cs` (only 5 descriptors).
- Gap: `pstack` appears solely as a config surface: `pstack.enabled` /
  `ULTRATHINK_PSTACK*` env (documented in the ultrathink submodule, itself
  uninitialized here) and a bundle skill-root pin note in
  `tests/Autonogrammer.Native.Tests/AgentLoop/LaunchContributionSiteTests.cs:62-70`.
  Confirm with the ultrathink submodule owner whether pstack is a skill root,
  a config flag, or a retired plugin; there is nothing to load from this repo.

## token-optimisation (`omp-token-opt`)

- Pin/source: separate repo `/root/src/repos/token-optimisation`
  (`omp-token-opt` 0.1.0, `package.json`: `omp`/`pi` extensions
  `["./src/index.ts"]`); its `src/` is a symlink into
  `claude-ultrathink/plugins/omp-token-opt/src/`. NOT a submodule of
  Autonogrammer.
- Load path: NOT-FOUND in `OmpPluginCatalog.cs` (no descriptor) — the host
  does not load it directly.
- Interface: `src/index.ts:404`
  `export default function tokenOpt(pi: PiLike): void`; feature flags
  `src/flags.ts` (8 flags, all default-off); ledger, graph/graphify, budgets,
  shared-cache, remote-sink, skim/pointer/refresh/redact (see
  `docs/discovery-map.md` §7).
- Gap: distribution path into the loop is UNKNOWN — likely arrives via the
  ultrathink submodule's plugin tree, but that is unverified while the
  submodule is uninitialized. Confirm before relying on it in bundle scope
  (`scripts/release/bundle-plugins.sh`).

## Note: `autonogrammer-hooks-omp` (in-tree, uncatalogued)

- In-tree `plugins/autonogrammer-hooks-omp/` (tracked tree
  `aa3dda39d04bf0a93aeb6508e893835de1417279`): `autonogrammer-hooks-omp`
  0.1.0, extensions `["./src/index.mjs"]` (`src/bridge.mjs`, `src/index.mjs`;
  `test/bridge.test.mjs`, `test/e2e.test.mjs`). No `OmpPluginCatalog.cs`
  entry — activation path UNKNOWN (likely loaded as a plain omp extension
  rather than through the agent-loop catalog). Flag for the plugin-connector lane.
