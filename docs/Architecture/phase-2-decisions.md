# Phase 2 – Technical decisions (defaults chosen where the handoff was silent)

| # | Decision | Why | Revisit |
|---|---|---|---|
| E1 | **Phase A core tables only**: Users, Players, Languages, PlayerLanguages, Zones, Locations, Quests, QuestSteps, PlayerQuests (handoff §10). Phase B tables come with the phases that use them | Build what is used; avoid speculative schema | Phase 5–7 |
| E2 | Keys per §10 standards: **uniqueidentifier** (UUID v7, sequential-friendly) for Users/Players, **INT** with fixed IDs for master data, **BIGINT identity** for PlayerQuests | §10 Database Standards; UUID v7 avoids clustered-index fragmentation | — |
| E3 | Enums (`CefrLevel`, `QuestType`, `QuestStepType`, `QuestStatus`) stored as **names** (`nvarchar(20)`) + **CHECK constraint** listing the allowed names | Readable data for DBAs/reports; DB rejects bad values | — |
| E4 | `Quests.Rewards` split into **`RewardExp` + `RewardCoins`** (INT, CHECK ≥ 0). Seed: A1 50/10, A2 80/15, B1 120/25 | Two typed columns are queryable and constrainable; JSON would not be | Balancing in Phase 7 |
| E5 | `QuestSteps.ContentJson` = `nvarchar(max)` with **`CHECK (ISJSON(...) = 1)`**. Content (incl. answers) is data, never game logic | Handoff §4 "Quest ต้องเป็น Data-driven" | — |
| E6 | **QuestSteps are not exposed by the API yet** — ContentJson contains answers (`correctOptionId`). Phase 5 adds a step endpoint that strips answers and evaluates on the server | Prevent cheating / answer leaks | Phase 5 |
| E7 | **Seed data via EF Core `HasData`** (in migrations): 3 languages (en active; ja, ko inactive), 4 MVP zones, 7 locations, 10 quests (§3 catalog), 4 steps for CITY-001 "Order Coffee" | Deterministic, versioned with the schema, applied by `database update` | Content tool later |
| E8 | Quest status rule (Phase 2): stored PlayerQuest status wins; otherwise **Locked** if player level < zone `RequiredLevel`, else **Available**. Office requires level 3 | Simple, testable rule (`QuestAvailability`) until the quest engine adds prerequisites | Phase 5 |
| E9 | One **Player per User** (unique FK). Register creates User + Player + PlayerLanguage(en, A1) in **one SaveChanges (one transaction)** | MVP has one character; no half-created accounts | — |
| E10 | **Auth = own e-mail/password + JWT bearer** (HMAC-SHA256, 60 min, claims `sub` + `jti` only). Passwords hashed with ASP.NET Core Identity **`PasswordHasher`** (PBKDF2); full Identity/EF stores not used | Meets §10 "never plain text"; small surface; Unity sends `Authorization: Bearer` | Refresh tokens, lockout, e-mail verification, age gate → later phase |
| E11 | `Jwt:SigningKey` is a **secret** (User Secrets / env `Jwt__SigningKey`, ≥ 32 bytes). Outside Development the API **fails at startup** without it. In Development a random key is generated per process (log in again after restart) | No secrets in git; zero-config local dev | — |
| E12 | Login returns the **same 401 message** for unknown e-mail and wrong password, and verifies a dummy hash for unknown e-mails | No user enumeration (by message or timing) | — |
| E13 | **Rate limit** `/api/v1/auth/*`: 10 requests/min per IP (fixed window, `RateLimiting:AuthPermitPerMinute`) → 429 | Brute-force protection (§15) | Behind a proxy: use forwarded IP |
| E14 | Endpoints are **Minimal APIs** in `Api/Endpoints/V1Endpoints.cs`; use cases return `Result<T>`; errors → RFC 7807 ProblemDetails (`400` validation with `errors`, `401`, `404`, `409`) | Thin endpoints, one error format for Unity | — |
| E15 | Read side: `IPlayerQueries` / `ICatalogQueries` (Application) implemented with EF projections + `AsNoTracking` in Infrastructure | No EF types leak into API; efficient queries | — |
| E16 | `/languages` and `/world/zones` are **public**; `/players/me` and `/quests` need a token | Catalog is not personal data; quest status is per player | — |
| E17 | API tests use the **EF Core InMemory** provider (seeded from HasData). SQL-only behaviour (unique index, CHECKs, migrations, seed) is tested against real **SQL Server** (`LQ_TEST_SQLSERVER`, CI) | Fast default tests + real-DB coverage | — |
| E18 | `Players.TotalExp` / `Coins` are **BIGINT**, CHECK ≥ 0; only the backend changes them | §4 Reward Rules; headroom | Phase 5 |
