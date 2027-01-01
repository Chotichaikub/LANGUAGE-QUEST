# Changelog / Implementation status

## MVP2 world – decoration, role-plays everywhere, Community Services (2027-01-01)

### Added
- **Role-play in every quest:** all 62 quests end with a short role-play, choose or type (43 added; voice not used).
- **Community Services zone:** a clinic, a bank and a post office on a new cross road (z = 110), plus a school library.
  - NPCs: Doctor Lee, Banker Omar, Postal clerk Rosa, Librarian June (roles Librarian, Doctor, BankClerk, PostalClerk).
  - Quests: A1-SCHOOL-003 "At the Library", A2-COMM-001 "See a Doctor", A2-COMM-002 "At the Post Office", B1-COMM-001 "Open a Bank Account".
  - Migration `CommunityZoneAndLibrary`.
- **Decoration (placeholder primitives):**
  - A wall colour per zone and roofs; the roof of the building you are in is hidden (`RoofController`).
  - Furniture in every building, chosen by the kind of place (desks, shelves, counters, beds, ATM, post box, …).
  - Trees, lamps and benches along the roads.
- **Tests:** props stay inside, keep the door lane and NPC places free; street furniture stays off roads, doors and spawn points.

### Changed
- 62 quests (A1 14, A2 14, B1 13, B2 11, C1 10), 37 NPCs, 8 zones, 19 locations.
- Tests that play CITY-001 or A1-HOME-001 now finish the closing role-play before completing the quest.

## MVP2 world – zones in the scene (2027-01-01)

### Added
- Town plan `WorldLayout` with 7 zones and all 15 locations; the scene generator builds every zone with buildings, doors, signs and location markers.
- All 33 NPCs placed in their locations from `content/en/npcs.json`.
- M = fast travel between zones; the HUD shows where the player is.
- Tests: `WorldLayoutTests`, `WorldLayoutContractTests`.

## MVP2 M2.7 – Release QA, v2.0.0 (2026-12-11)

### Added
- **Delete account:** `POST /api/v1/players/me/delete` (password required) and Settings (O) → "ลบบัญชีและข้อมูลทั้งหมด".
- **Performance smoke test** for the busiest endpoints.
- **Release notes and checklist:** `docs/Release/v2.0.0-mvp2.md`.

### Changed
- Windows build version 2.0.0.
- Password boxes hide what is typed; the key that opens a text box no longer types into it.

## MVP2 M2.6 – C1 content & capstone (2026-12-11)

### Added
- **C1:** 9 quests + capstone C1-BIZ-004 "Global Business Challenge"; every C1 quest ends with a free role-play.
- **World:** NPC roles Executive, Partner, Professor (migration `C1NpcRoles`) and 5 NPCs.
- **Editorial QA:** `tools/content_qa.py` writes `docs/MVP2/qa-report.md` and runs in CI.
- **Tests:** C1 gate test; the end-to-end test now completes every quest A1–C1.

### Changed
- Hints that were only English patterns start with "รูปประโยค:" (content versions +1).

## MVP2 M2.5 – AI NPC role-play (2026-12-11)

### Added
- **RolePlay step type:** scenario-bounded conversation with an NPC; choose a reply or type your own. Guided (A1–A2), mixed (B1), free (B2–C1).
- **API:** `POST /api/v1/ai/conversations` and `POST /api/v1/ai/conversations/{id}/messages` with a structured response (NPC text, hint, choices, outcome, correction, model answer, scores, next step, safety flags).
- **Safety guard:** personal data, contact/meeting requests, prompt injection and unsafe words are blocked, not scored and not stored.
- **Table `AiConversations`** (migration `RolePlayConversations`): scores and counters only, no player messages.
- **Content:** role-plays in A1-HOME-002 and the 4 checkpoints.
- **Unity:** role-play renderer in the quest flow.
- **Tests:** rules, safety, validator, API, client, SQL, and an end-to-end run of every A1–B2 quest.

### Changed
- A RolePlay step is passed by submitting the finished conversation (`conversationId`).
- The Speaking prompt says "type"; there is no microphone text.

## MVP2 M2.4 – B1–B2 content (2026-12-11, for approval)

### Added
- **B1:** 11 quests + checkpoint B1-OFFICE-004 "Your First Work Assignment" (booking problems, missed connections, emergencies, stories, opinions, processes, tech problems, meetings, emails, skills, interviews).
- **B2:** 10 quests + checkpoint B2-BIZ-004 "Client Project Review" (leading meetings, disagreeing professionally, presenting results, feedback, client briefs, negotiation, complaints, STAR interviews, proposals, cultural misunderstandings).
- **World:** zones CAREER and BUSINESS with 4 locations (migration `CareerAndBusinessZones`), 5 NPC roles and 11 NPCs.
- **Gates:** the A2 checkpoint opens B1; the B1 checkpoint opens B2.
- **Tests:** B1/B2 gate test; content, catalog, importer and SQL counts updated.

### Changed
- B1-OFFICE-001 and B1-OFFICE-002 are no longer planned stubs (content version 3).

## MVP2 M2.3 – Assessment & progress (2026-12-11, for approval)

### Added
- **Pass/fail and attempts:**
  - Quests pass at 70 (checkpoints 75). A failed try gives no reward and can be retried from step 1.
  - Table `QuestAttempts` stores every finished try (score, mistakes, dimensions, content version). New endpoint `GET /quests/{quest}/attempts`.
- **Assessment result:** dimensions from the first try of each graded step, Thai strengths and tips, and model answers for hard steps.
- **7 skills:** Vocabulary, Grammar and Pragmatics replace GrammarVocabulary. Skills are measured from rubric scores and dimensions.
- **Checkpoints:** A1-CITY-004 "First Day in Town" and A2-TRAVEL-003 "Plan a Weekend Trip". The A1 checkpoint gates every A2 entry quest; the A2 checkpoint gates B1.
- **Unity:** result screen with retry and model answers; "[ลองใหม่]" on the Quest Board; 7 skills on the dashboard.
- **Migration** `AssessmentAndSkills`.
- **Tests:** assessment rules, fail/retry/attempts flow, checkpoint gates, client texts, Unity EditMode.

### Changed
- `GrammarVocabulary` progress records are migrated to `Vocabulary`.
- Starting a failed quest begins a new try.
- Submitting a step on a failed quest returns `409 quest_failed`.

## MVP2 M2.2 – A1–A2 content (2026-12-11, for approval)

### Added
- **All 23 A1–A2 quests** of the MVP2 catalogue are playable (12 A1 + 11 A2). Each has a guided dialogue, vocabulary, match, a listening or reading question, a sentence to arrange, and speaking/writing.
- **World:** zone **TRAVEL** (airport, hotel, tour desk) and a **restaurant** in CITY, from migration `TravelZoneAndNpcRoles`; 10 new NPC roles.
- **Content:**
  - `content/en/npcs.json` (16 NPCs) and `content/en/dialogues/*.json` (20 dialogues), validated and imported with the quests.
  - The words of vocabulary steps go into the vocabulary bank (about 115 words), so finished quests feed the review deck (R).
- **Learning path:** prerequisite chains per zone; entry points A1-HOME-001 and A1-CITY-001.
- **Review sheet:** `tools/content_review.py` writes `docs/MVP2/content-review.md`.
- **Tests:** NPC and dialogue validation, reachability of every ready quest, importer (NPCs, dialogues, words, idempotent), planned quests can't start, vocabulary from a quest reaches the deck, SQL Server counts.
- **Docs:** `docs/MVP2/M2.2-decisions.md`, content README.

### Changed
- A1-HOME-003 now follows A1-HOME-002.
- A2-CITY-001/002 and A2-OFFICE-001 changed from planned to ready, keeping their ids and MVP1 codes.
- A1-SCHOOL-001/002 changed from planned to ready.
- Zone order is now HOME → SCHOOL → CITY → TRAVEL → OFFICE.

## MVP2 M2.1 – Quest engine (2026-12-11, for approval)

### Added
- **Data-driven quests.**
  - Quests now live in `content/en/quests/<CEFR>/<CODE>.json`: 10 files, of which 3 are playable (A1-HOME-001, A1-HOME-003, A1-CITY-001) and 7 are planned.
  - `QuestContentValidator` checks codes, CEFR, zone and location, step contracts, rubrics and prerequisite cycles. CI runs it on every change to `content/**`.
  - `ContentImporter` is transactional and idempotent, requires a `contentVersion` bump when content changes, and renames codes only through `legacyCode`. It runs at API start in Development.
- **Migration `QuestEngineV2`.**
  - Quest metadata, `QuestPrerequisites` and `PlayerQuestSteps` (step attempts, best score, dimension scores).
  - Existing quest rows and player progress are kept; codes are renamed by the importer.
- **New step types.** `MatchVocabulary` and `ArrangeSentence` (stable server-side shuffles; ids never reveal the answer). `Listening` uses a transcript until audio exists.
- **Free-text rubric.** `Speaking` and `Writing` accept paraphrases through required concepts with alternatives. Feedback names the missing ideas in Thai, and each answer returns a score and dimension scores.
- **API.**
  - New: `GET /quests/path`; `POST /quests/{quest}/steps/{stepKey}/submit`.
  - `409 quest_locked` now lists the missing prerequisites.
  - MVP1 codes (e.g. `CITY-001`) still resolve.
- **Unity.**
  - New: Quest Board (**Q**: level → quests → details → play, no NPC needed).
  - `QuestController` now picks the screen for each step type from a registry.
  - Screens for Match, Arrange and Listening; dialogue steps load their own dialogue.
  - Choice keys 1–9; HUD hint.
- **Tests.** Validator, evaluators and shuffles, importer rules, v2 endpoints, client contract (board + sessions), client unit tests, Unity EditMode (JsonUtility MVP2 fields), and SQL Server (import after migrate, new indexes).
- **Docs.** `docs/MVP2/M2.1-decisions.md`, API doc, README §14, `.http` samples.

### Changed
- Quest codes were renamed to MVP2 codes (e.g. `CITY-001` → `A1-CITY-001`); see the decisions doc for the full table.
- `SCHOOL-002` is now A1 (`A1-SCHOOL-002`).
- Recommendations skip quests whose prerequisites are not done.

### Known limitations
- New A1-HOME words do not enter the review deck yet (vocabulary import in M2.2).
- Full quest attempts history is planned for M2.3.

## Phase 8B – QA & release v1.0.0 (2026-12-10)

### Added
- API failure handling: `TransientFailureExceptionHandler` — database errors / timeouts → `503 service_unavailable` + `Retry-After: 5`, nothing internal in the body; Unity shows "เซิร์ฟเวอร์ไม่พร้อมชั่วคราว…".
- QA scenario tests (handoff §15): save/restore over three sessions, every action repeated after a lost response, duplicate registration, API failure (503 + wrapped exceptions).
- Unity: menu **Language Quest → Build Windows (x64)** → `Builds/Windows/LanguageQuest.exe` (git-ignored), product "Language Quest" 1.0.0, windowed 1280×720; HUD shows the version.
- Release notes: `docs/Release/v1.0.0-mvp.md` (MVP acceptance §14, quality §15, how to run, known issues); README §13.

### Not in this release (decided)
- Android build, daily quests, real AI / speech vendors, character appearance editor.

## Phase 8A – Gamification & polish (2026-12-10)

### Added
- Backend: tables `Achievements` (6 seeded) and `PlayerAchievements`, `AiUsage.FreeTalksCompleted` (migration `AddAchievements`); `AchievementService` (server-side, granted once, cascades to LEVEL_2); `GET /achievements`, `GET /players/me/dashboard`; `newAchievements` in quest completion, review and free-chat responses.
- Unity: progress screen (**P**) shows the dashboard and an achievements list; "ปลดล็อกความสำเร็จ" lines in quest results, review feedback and free talk; HUD refreshes after each conversation; **O** settings (text size, Thai translation default) with `DialoguePanel.SetTextScale`; `ApiRetryPolicy` (one retry for GETs on network errors / 502-504).
- Tests: achievement rules / seed, API flow (cascade, once only), SQL Server parallel evaluations, client contract, `AchievementFlow` / `GameSettings` / `ApiRetryPolicy`, Unity EditMode (+3).
- Docs: `docs/Architecture/phase-8a-decisions.md`, API doc, README §12.

### Changed
- Reviews before a word is due no longer move it up a box (prevents mastery farming).
- Unity 6.7 warnings UAL0010/UAL0013 fixed with `[NoAutoStaticsCleanup]`.

### Remaining
- Phase 8B: QA (duplicate requests, network interruption, API failure, save/restore) and the Windows build; release notes.

## Phase 7 – AI & voice (2026-12-10)

Offline-first by agreement: no AI / speech vendor yet, no keys, no cost. Providers plug in later by name.

### Added
- Backend AI gateway: `IAiChatProvider` / `ISpeechToTextProvider` / `ITextToSpeechProvider`, Offline implementations, provider selection by `Ai:*Provider` with fallback to Offline; `ScenarioMatcher` (free talk follows the NPC's dialogue graph) and `NpcPrompt` (scene-constrained system prompt for future providers); timeout / error / empty reply → scripted reply.
- APIs: `GET /ai/status`, `POST /npcs/{npcCode}/chat`, `POST /speech/transcribe`, `POST /speech/synthesize` (503 `speech_unavailable` while offline); per-user rate limit `ai`; daily quotas in new table `AiUsage` (migration `AddAiUsage`); `ErrorType.TooManyRequests` → 429.
- Unity: `FreeTalkController` — **F** near an NPC = free talk (type English, NPC answers with Thai translation, feedback colour, hint and example replies, remaining messages); `[F] คุยอิสระ` prompt and HUD hint; Home_Test scene creator adds it.
- `scripts/set-ai-key.cmd` (stores a provider key in User Secrets for later).
- Tests: matcher / prompt / options, chat flow, validation, daily limit, fake providers (phrasing, cut, throw / empty / timeout fallback, unknown / unavailable), speech plug-in with quotas, SQL Server unique index, client contract (JsonUtility-style), `FreeTalkFlow` texts, Unity EditMode (+3).
- Docs: `docs/Architecture/phase-7-decisions.md`, API doc, README §11.

### Remaining
- Choose and add real providers (chat, STT, TTS) and microphone capture in Unity.
- Phase 8: polish & release.

## Phase 6 – Learning engine (2026-12-10)

### Added
- Backend: tables `Vocabulary` (12 seeded words with Thai reading + Thai meaning), `PlayerVocabulary` (5-box Leitner), `PlayerMistakes`, `PlayerProgress` (migration `AddLearningEngine`); CITY-001 step 3 tagged `mistakeType: Politeness`.
- Quest step answers now record skill measurements and mistakes, and vocabulary steps add words to the review deck — in the same transaction as quest progress.
- APIs: `GET /vocabulary`, `GET`/`POST /learning/review`, `GET /learning/progress`, `GET /learning/recommendations`.
- Unity: `LearningController` — **R** vocabulary review (4-choice meanings, feedback with example and next review time), **P** progress (5 skill bars — same glyph in two colours so they line up, vocabulary summary, mistakes, recommendations); `DialogueController.OpenSystemConversation`; HUD hint.
- Tests: Leitner / rules / recorder through the API, review & progress flows, recommendations, SQL Server seed, client contract (JsonUtility-style), `LearningFlow` texts, Unity EditMode (14).
- Docs: `docs/Architecture/phase-6-decisions.md`, API doc, README §10.

### Remaining
- Quest step content for the other 9 quests; audio files for vocabulary.

## Phase 5 – Quest engine (2026-12-10) — *in PR; pending verification on developer machine*

### Added
- Backend: `GET /quests/{quest}`, `POST /quests/{quest}/start`, `POST /quests/{quest}/steps/{n}/submit`, `POST /quests/{quest}/complete` (id or code); server-side answer checks (multiple choice, typed speaking key phrases, learning steps); score 100 − 10/mistake; levels (L2 100, L3 250, L4 450 EXP …); `expForNextLevel` on `players/me`.
- Idempotent rewards: one transaction (quest + player + ledger), `RewardTransactions` with unique (player, quest, source), `rowversion` on Players/PlayerQuests, retry on conflict; migration `AddQuestProgressAndRewards` (+ CITY-001 step 1 linked to `DLG-CITY-001-ORDER`).
- Unity: login/register screen in Boot (`LoginPanel`, token in memory only via `AuthSession`), `ApiClient.PostJson` + bearer token, `QuestController` (offer/resume, dialogue → vocabulary → multiple choice → typed speaking → complete → result, retry screens), HUD badge (level / EXP / coins), text input + custom screens in the dialogue panel.
- Tests: domain/evaluation rules, full API flow incl. duplicate start/submit/complete and wrong answers, SQL Server test with 5 parallel completes (one reward), client contract tests (JsonUtility-style responses and request bodies), `AuthSession`/`AuthMessages`/`QuestFlow` under .NET, Unity EditMode (12).
- Docs: `docs/Architecture/phase-5-decisions.md`, API doc, README §9.

### Remaining
- Phase 6: learning engine (vocabulary & grammar feedback, spaced repetition, progress).
- Steps for the other 9 quests (content), quest board UI, refresh tokens.

## Phase 4 – NPC & Dialogue (2026-12-10) — *in PR; pending verification in Unity on developer machine*

### Added
- Backend: tables `Npcs`, `Dialogues` (migration `AddNpcsAndDialogues`), seed NPCs Sam (HOME_HOUSE) and Mia the barista (CITY_COFFEE_SHOP) with guided dialogues `DLG-HOME-001-HELLO` and `DLG-CITY-001-ORDER`; `DialogueContent` parser/validator; `GET /api/v1/npcs`, `GET /api/v1/dialogues/{code}`; `ErrorType.Unavailable` → 503.
- Unity: `NpcCharacter`, `PlayerInteractor` + `InteractionMath` (interaction detection, `[E] คุยกับ ...` prompt), `DialogueRunner` (guided conversation state machine), `DialogueController` (API loading, caching, fallback line, keyboard/mouse/gamepad), `DialoguePanel` (UI Toolkit, Thai translation/hint toggles, coloured feedback), `IInputModeSwitch` (mute gameplay input while talking), `ApiClient.GetJsonArray`.
- Home_Test: NPCs Sam (in the house) and Mia (behind a counter at the Coffee Shop), dialogue UI object, PanelSettings/theme in `Assets/UI`, Sarabun font (OFL) in `Assets/Art/Fonts`.
- Tests: dialogue content validation, NPC/dialogue endpoints, SQL Server seed + queries, Unity-client contract test (Api.Tests plays every seeded dialogue with the client runner), `DialogueRunner`/`InteractionMath`/`ApiJson` under .NET; Unity EditMode (JsonUtility parsing) and PlayMode (interaction targeting).
- Docs: `docs/Architecture/phase-4-decisions.md`, API doc, README §8.

### Remaining
- Phase 5: quest engine (start/complete, step state, idempotent EXP/coins) using the dialogue result.
- Touch "tap to talk" and on-screen buttons → Phase 8.

## Phase 3 – Unity core (2026-12-10) — *in PR; pending verification in Unity on developer machine*

### Added
- Unity project baseline (Unity 6.7 LTS, URP, Input System) with template samples removed; URP settings in `Assets/Settings`.
- Input abstraction: `IPlayerInput` / `PlayerInputState`, `InputSystemPlayerInput` (keyboard/mouse + gamepad, cursor lock), `PlayerInputActions` (code-built action map), `ScriptedPlayerInput`.
- `PlayerController` (CharacterController: camera-relative walk/run, turning, gravity, steps/slopes, respawn).
- `ThirdPersonCamera` (orbit, pitch clamp, sphere-cast wall collision).
- Test environment: menu **Language Quest > Create Home Test Scene** → `Assets/Scenes/Home_Test.unity` (house, path, Coffee Shop block, ramp, stairs, pillars, `LocationMarker` zones `HOME_HOUSE` / `CITY_COFFEE_SHOP`), placeholder materials, IMGUI controls HUD.
- Boot flow: auto-continue to `Home_Test` when healthy, Retry / Continue offline otherwise; Build Settings order Boot → Home_Test.
- Tests: Unity EditMode (input map, boot decision, math smoke) and PlayMode (walk, land, sprint, camera-relative movement, respawn, camera collision, pitch clamp); .NET tests for `MovementMath`, `CameraMath`, `BootDecision` in CI.
- Docs: `docs/Architecture/phase-3-decisions.md`, README §7.

### Fixed
- Boot scene creator saved the `ApiClientSettings` reference as None; readiness check now enforces its 5 s timeout (LocalDB cold start); `Microsoft.Bcl.Cryptography` pinned to 10.0.16 (NU1903).

### Remaining
- Phase 4: NPC prefab, interaction detection (uses `LocationMarker`), dialogue UI, data-driven guided conversation.
- Touch controls for Android → Phase 8 (attach to the same input actions).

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
