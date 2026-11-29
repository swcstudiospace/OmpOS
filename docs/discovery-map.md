# Discovery Map — Wave 1 (Refs SPE-40477)

Status: Recorded 2026-11-28 — read-only inventory of repo layout, RPC boundary, auth surface, CI gates, and plugin roster gaps.


Worktree HEAD: `ac1236c5` (origin/main, 2026-11-28). All paths below are
relative to the repo root at that commit. No builds, no linters, no tests run.

## 1. Grounders (read-only)

- `dotnet --info` (head): .NET SDK **10.0.402**, MSBuild 18.9.15, runtime
  OS Ubuntu 24.04 / linux-x64. No workloads installed.
- `gh release list` (top 8): `v0.20.28` Latest (2026-11-28),
  `v0.20.27` Draft, `v0.20.26` Draft, `v0.20.0`, `v0.20.0-rc.1`
  Pre-release, `v0.19.1`, `v0.17.0`, `preview-0.17.0-rc1` Pre-release.
- `gh run list` (top 8): latest `v0.20.28` push is green across
  `desktop-release`, `ci`, `release`. One red: `desktop-release` on
  `v0.20.27` (failure); all other listed runs `success`.

## 2. Repo layout

| Area | Evidence path | Status |
|---|---|---|
| Full solution | `Autonogrammer.slnx` (122 `Project Path` entries) | present |
| Linux solution filter | `Autonogrammer.Linux.slnf` (JSON filter over `Autonogrammer.slnx`) | present |
| Build orchestration | `Directory.Build.props`, `Directory.Packages.props`, `packages.lock.json`, `global.json` | present |
| Key manifests (62 `*.csproj` under `src/`, `services/`, `apps/`) | `src/Autonogrammer.Contracts/`, `src/Autonogrammer.Accounts/`, `src/Autonogrammer.EngineHost/`, `src/Autonogrammer.Harness.Rpc/`, `services/Autonogrammer.Api/`, `services/Autonogrammer.AgentWorker/`, `apps/Autonogrammer.Web/`, `apps/Autonogrammer.Android/`, `apps/Autonogrammer.Native/` | present |
| Web / mobile / desktop heads | `apps/Autonogrammer.Web/`, `apps/Autonogrammer.Android/`, `apps/Autonogrammer.Native/` | present |
| Backend services | `services/Autonogrammer.Api/`, `services/Autonogrammer.AgentWorker/` | present |
| Coordination / memory plane | `src/Autonogrammer.Coordination/`, `src/Autonogrammer.Coordination.Dragonfly/`, `src/Autonogrammer.Cowork*/` | present |
| Deploy / packaging inputs | `deploy/`, `packaging/`, `scripts/release/` | present |

## 3. Omp RPC boundary

Wrapper + client live in `src/Autonogrammer.Harness.Rpc/`:

- `OmpRpcClient.cs:18` — `public sealed class OmpRpcClient` (outbound client)
- `OmpRpcSession.cs:31` — `public sealed class OmpRpcSession` (session)
- `OmpRpcProcess.cs:18` — `public sealed class OmpRpcProcess : IRpcTransport` (child-process transport)
- `RpcHarnessSession.cs:18`, `RpcHarnessSessionFactory.cs:28` (harness adapter)
- `RpcProtocol/` — `OmpRpcFrames.cs`, `OmpRpcJsonContext.cs`, `PromptCommand.cs`, `RpcCommand.cs`
- `IRpcTransport.cs:7`, `IRpcSessionStarter.cs:10`, `OmpRpcClientStarter.cs:6`, `OmpRpcClientOptions.cs`, `OmpVersionProbe.cs`, `RpcChunkAssembler.cs`

## 4. Plugin loader + host/composition

- Loader catalog: `src/Autonogrammer.Harness.AgentLoop/Plugins/OmpPluginCatalog.cs:7`
  (`public static class OmpPluginCatalog`; 5 descriptors in composition
  order: ultrathink → swarm → substrate → gsd → realm; see
  `docs/plugin-roster.md` for per-plugin lines).
- Launch planning: `src/Autonogrammer.Harness.AgentLoop/Launch/OmpLaunchPlanner.cs:13`
  (`public static class OmpLaunchPlanner`), `OmpLaunchPlan.cs`.
- Stage composition: `src/Autonogrammer.Harness.AgentLoop/Stages/CompositeStageSource.cs:16`,
  `src/Autonogrammer.Harness.ComputerUse/ComputerUseComposition.cs:11`.
- Plugin host runtime: `src/Autonogrammer.Harness.Plugins/` —
  `PluginHost.cs:7`, `PluginManifestParser.cs:10`, `HookRunner.cs:18`,
  `HookRegistry.cs:12`, plus `PluginStateStore.cs`, `PluginQuarantine.cs`,
  `LoadedPlugin.cs`, `PluginLoadReport.cs`.

## 5. Auth / account + secure storage

- Supabase/GoTrue client: `src/Autonogrammer.Accounts/GoTrueClient.cs:17`,
  `GoTrueOptions.cs`, `GoTrueSession.cs`, `Pkce.cs`, `SiweMessage.cs:12`-area (`SiweMessage.cs`, `SiweFields.cs`), `Keccak256.cs`.
- Session + sign-in flow: `src/Autonogrammer.Accounts/AccountSessionManager.cs:18`,
  `SignInCoordinator.cs:12`; desktop: `src/Autonogrammer.Accounts.Desktop/PkceSignInFlow.cs:20`,
  `AccountSecretStoreSelector.cs:19` (`ISecretStore`), `LoopbackListener.cs`, `CrossProcessFileLock.cs`.
- Secret-store abstraction: `src/Autonogrammer.Harness.Secrets/ISecretStore.cs:24`.
- OS stores: `src/Autonogrammer.Harness.Secrets.Os/OsSecretStore.cs:22`,
  `MacosKeychainStore.cs:10`, `IKeychainApi.cs`, `KeychainNativeApi.cs`, `KeychainNativeMethods.cs`.

## 6. CI / release

| Workflow | Gates / jobs |
|---|---|
| `.github/workflows/ci.yml` (`name: ci`) | `build-test` (bootstrap mirror + audit/scan/compose gates; inits public plugin submodules, private `agent-substrate` only with `SUBMODULE_TOKEN`), `image-scan` (push-only: podman build + trivy via `scripts/ci/scan-images.sh`), `android` (head build, no device), `desktop` |
| `.github/workflows/release.yml` (`name: release`) | `release` (tag==VersionPrefix gate, changelog gate, creates **draft-only** GitHub release, never publishes), `artifacts` (build + attestations) |
| `.github/workflows/desktop-release.yml` (`name: desktop-release`) | `package` (per-RID: pinned SDK, plugin submodules incl. private substrate, plugin bundling at pinned commits, deb/dmg/Inno Setup packaging, installer smoke test), `release` (attaches desktop files to the draft, then publishes) |
| `.github/workflows/codeql.yml` | `analyze` (scheduled + dispatch) |
| `.github/workflows/scorecard.yml` | `analysis` (scheduled + dispatch) |

Release scripts: `scripts/release/` (`bundle-plugins.sh`, `package-desktop.sh`,
`package-deb.sh`, `package-dmg.sh`, `verify_desktop_assets.py`,
`test_verify_desktop_assets.py`, `macos-adhoc-sign.sh`, `windows/`);
`scripts/ci/` (`check-*.sh`, `install-*.sh`, `plugin-node-tests.sh`,
`snapshot-omp-deps.sh`, `scan-images.sh`, `secret-scan.sh`, `repo-checks.sh`);
`scripts/github/` (`apply-repo-settings.sh`, `read-back.sh`).

## 7. token-optimisation interface (`/root/src/repos/token-optimisation/`)

Separate repo, **not** a submodule of Autonogrammer. `src/` is a symlink to
`claude-ultrathink/plugins/omp-token-opt/src/`. `package.json`:
`omp-token-opt` 0.1.0, `"omp"/"pi" extensions: ["./src/index.ts"]`.
Entry: `src/index.ts:404` — `export default function tokenOpt(pi: PiLike): void`
(registers the `token-opt:savings` event reporter, ledger, budget caps).
Modules: `budget.ts`, `compress.ts`, `estimate.ts`, `flags.ts`
(8 flags, all default-off, `TOKEN_OPT_FF_*` env), `graph.ts` (graphify),
`ledger.ts` (async-writes opt), `shared-cache.ts`, `remote-sink.ts`
(Timescale), `skim.ts`, `pointer.ts` (`GRAPH_POINTER`), `refresh.ts`,
`redact.ts`, `bounded-set.ts`. Constants: `SEEN_MAX_ENTRIES = 4096`,
`SESSION_COSTS_MAX = 64`.

## 8. UNKNOWN items

- No `PluginLoadAudit` findings file exists at worktree HEAD, so there was
  nothing to reuse; the roster is freshly derived and every claim is verified
  against HEAD `ac1236c5`.
- Submodule contents (ultrathink/swarm/substrate/realm) are uninitialized in a
  fresh worktree (`git submodule status` shows all four `-` prefixed); pins are
  from `git ls-tree HEAD plugins/` — contents unverified locally.
- `pstack` has no load path in this repo (see roster gap note).
- Distribution path of `omp-token-opt` into the Autonogrammer loop is unconfirmed
  (no catalog entry; likely arrives via the ultrathink submodule).
