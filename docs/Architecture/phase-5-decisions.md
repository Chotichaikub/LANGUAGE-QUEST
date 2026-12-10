# Phase 5 – Quest engine: technical decisions

Scope per handoff §17: *quest state machine, steps, completion, idempotent rewards.*
Completes the §3 vertical slice: Mia → accept *Order Coffee* → 4 steps → EXP/Coins → saved progress.

| # | Decision | Why | Revisit |
|---|---|---|---|
| H1 | Endpoints `GET /quests/{quest}`, `POST /quests/{quest}/start`, `POST /quests/{quest}/steps/{n}/submit`, `POST /quests/{quest}/complete`; `{quest}` = id **or** code | Backlog §11 start/complete + a step endpoint so answers are checked one step at a time; codes are what Unity knows from dialogues | — |
| H2 | **Answers never reach the client**: step DTO is a flat typed shape without `correctOptionId`, `expectedPhrases`, `sampleAnswer` (sample shown only after passing) | Rewards must not be farmable by reading the payload | — |
| H3 | Server-side evaluation: MultipleChoice = option id; Speaking (text fallback) / Writing = all expected phrases present as whole words after normalisation; Dialogue / Vocabulary = `completed: true` | Simple, explainable rules for the MVP | Phase 6 learning engine (grammar/vocabulary feedback), Phase 7 STT + AI evaluation |
| H4 | Steps strictly in order; wrong answers count mistakes and allow retry; resubmitting an already passed step returns `alreadyPassed` (no change) | Safe network retries (handoff §15 duplicate requests) | — |
| H5 | **Score = 100 − 10 × mistakes** (min 0), stored on `PlayerQuests.Score` | Reward understanding, not speed (handoff §4) | Learning analytics in Phase 6 |
| H6 | Rewards: one `SaveChanges` transaction (quest Completed + player EXP/Coins/level + ledger row). New table **`RewardTransactions`** with unique (PlayerId, QuestId, Source); `rowversion` on `Players` and `PlayerQuests`; on conflict re-read and retry (max 3) → later requests get `alreadyCompleted` | The database itself refuses a second reward; verified by a SQL Server test firing 5 parallel completes | Daily quests: Source per day |
| H7 | No `Idempotency-Key` header | Completion is naturally idempotent per (player, quest) through the ledger; a header adds nothing here | Purchases / non-unique actions later |
| H8 | **Levels**: L2 = 100, L3 = 250, L4 = 450 … (+50 EXP per level step), max 50; `expForNextLevel` returned to the client | Office (level 3) unlocks after a few A1–A2 quests | Balance after playtests |
| H9 | Unity login/register screen in Boot (UI Toolkit). Token **in memory only** (`AuthSession`); only the e-mail is remembered (PlayerPrefs). "Play offline" = practice without quests | A JWT in PlayerPrefs would be plain text on disk; tokens last 60 min anyway | Refresh tokens + OS secure storage |
| H10 | `QuestController` plugs into `DialogueController` via `IConversationExtension` and reuses the dialogue panel (custom screens with choices / text box). Progress is saved after every step, so closing and talking again resumes | One UI, one input model; quest flow stays out of the dialogue code | Quest board / tracker UI |
| H11 | Contract tests link the Unity DTOs into Api.Tests: responses read JsonUtility-style and request bodies written JsonUtility-style (all fields, `""` for empty strings) | JsonUtility quirks broke Phase 4 once; now caught in CI | — |
