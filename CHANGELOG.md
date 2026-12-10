# Changelog / Implementation status

## Phase 2 – Core backend (2026-12-10) — *in PR, CI green; pending verification on developer machine*

### Added
- Domain entities + EF Core configurations for the Phase A core tables: Users, Players, Languages, PlayerLanguages, Zones, Locations, Quests, QuestSteps, PlayerQuests (FKs, unique indexes, CHECK constraints, UTC `datetime2`).
- Migration `AddCoreTables` with seed data: languages (en active; ja/ko inactive), 4 MVP zones, 7 locations, the 10-quest catalog (handoff §3) and the 4 steps of CITY-001 "Order Coffee".
- Auth: `POST /api/v1/auth/register`, `POST /api/v1/auth/login` (PBKDF2 password hashing, JWT bearer, rate limited, no user enumeration).
- `GET /api/v1/players/me`, `GET /api/v1/languages`, `GET /api/v1/world/zones`, `GET /api/v1/quests` (filters: languageCode, zoneCode, levelCode; per-player status).
- Tests: API (in-memory EF), validators, quest availability rule, SQL Server round trip (migrate + seed + register/login/queries).
- Docs: `docs/Architecture/phase-2-decisions.md`, `docs/API/v1-endpoints.md`, README §6.

### Remaining
- Quest start/complete + idempotent rewards, step content endpoint (answers stripped) → Phase 5.
- Refresh tokens, account lockout, age gate / parental settings → later phase.
- Unity: login screen + calling these endpoints → Phase 3.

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
- Phase 2: delivered (see above).
- Phase 3+: see handoff §17 Implementation Order.
