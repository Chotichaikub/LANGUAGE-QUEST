# Changelog / Implementation status

## Phase 1 – Foundation (2026-12-09) — *delivered, pending verification on developer machine*

### Added
- Repository layout per handoff §9, `.gitignore` / `.gitattributes` / `.editorconfig`.
- `server/LanguageQuest.sln` with layered projects: Domain, Application, Infrastructure, Api.
- EF Core 10 + SQL Server: `LanguageQuestDbContext`, options validation, baseline migration `InitialCreate`.
- Health endpoints `GET /api/v1/health/live` and `GET /api/v1/health/ready` (DB check, 5 s timeout, 503 when unhealthy), ProblemDetails for errors.
- Tests: API (in-memory host), Infrastructure (registration, unreachable DB, real SQL Server migration test gated by `LQ_TEST_SQLSERVER`), Unity URL builder under .NET.
- Unity: runtime/editor/test assembly definitions, `ApiClient`, `ApiClientSettings`, `BootHealthCheck`, menu `Language Quest > Create Boot Scene`, EditMode tests.
- GitHub Actions `server-ci` (build, migration snapshot check, tests with SQL Server 2022 container).
- `scripts/verify-phase1.ps1` / `.sh`.

### Remaining (next phases)
- Phase 2: Core tables (Users, Players, Languages, Zones, Locations, Quests, QuestSteps, PlayerQuests), seed data, auth + player/language/world/quest APIs.
- Phase 3+: see handoff §17 Implementation Order.
