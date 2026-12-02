# Production file-size ledger

Status: Active ledger (Phase 98, 2026-12-02); enforced by ProductionFileSizeTests.

Production `.cs` files under `src/`, `services/`, and `apps/` over 1000 lines
(excluding `obj/`, `bin/`, and `TestData/`). New files over 1000 lines must be
added here by `ProductionFileSizeTests`, or decomposed below the limit.

| Path | Lines | Reason |
| --- | ---: | --- |
| src/Autonogrammer.Harness.Acp/AcpAgentSession.cs | 2590 | legacy - decomposition candidate |
| src/Autonogrammer.Native.Views/MainView.axaml.cs | 1889 | legacy - decomposition candidate |
| apps/Autonogrammer.Native/Agents/SessionEngineSet.cs | 1494 | legacy - decomposition candidate |
| src/Autonogrammer.Sessions.Postgres/PostgresDispatchStore.cs | 1486 | legacy - decomposition candidate |
| src/Autonogrammer.Presentation/Commands/SlashCommandCatalogue.cs | 1420 | legacy - decomposition candidate |
| src/Autonogrammer.Presentation/Automations/AutomationEditorModel.cs | 1154 | legacy - decomposition candidate |
| src/Autonogrammer.Harness.Rpc/OmpRpcSession.cs | 1148 | legacy - decomposition candidate |
| src/Autonogrammer.Native.Views/Sessions/AgentSessionRuntime.cs | 1055 | legacy - decomposition candidate |
