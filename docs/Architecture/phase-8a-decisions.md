# Phase 8A – Gamification & polish: technical decisions

Scope agreed (2026-12-10): achievements, learning dashboard, player settings, Unity 6.7 statics warnings,
network-interruption handling. **No daily quest** (only 2 quests have content). Phase 8B = QA + **Windows build only**.

| # | Decision | Why | Revisit |
|---|---|---|---|
| G1 | Tables from §10: **`Achievements`** (+ `NameTh`, `Criterion`, `Target`, `SortOrder`, `IsActive`) and **`PlayerAchievements`** (+ `RewardExp` = what was granted). Criterion is data: QuestsCompleted, PlayerLevel, WordsLearned, WordsMastered, ReviewsAnswered, FreeTalksCompleted | New achievements = new rows, no code (data-driven) | More criteria when content grows |
| G2 | 6 seeded achievements: FIRST_QUEST 20, WORDS_5 10, REVIEW_10 20, FREE_TALK_1 20, LEVEL_2 10, MASTER_1 30 EXP; no coins | Small rewards that encourage each learning activity once | Balance with real play data |
| G3 | Earned **only on the server**, after quest completion, reviews and finished free talk (and when the list/dashboard is opened, to catch up). Row + EXP in one SaveChanges; unique (PlayerId, AchievementId) + Players row version → granted once even with parallel requests (SQL Server test with 5 parallel evaluations) | §4 reward rules | — |
| G4 | Evaluation repeats until stable (max 5 rounds) so EXP from one achievement can unlock LEVEL_2 in the same response | Player sees the whole cascade at once | — |
| G5 | Responses of quest complete / review / free chat get an additive `newAchievements` array; Unity shows "ปลดล็อกความสำเร็จ: …" in the existing result/feedback text; the HUD refreshes after every conversation | No new UI system; old clients ignore the field | Toast animation (art) later |
| G6 | **Early reviews no longer promote**: a correct review before `NextReviewAt` counts (CorrectCount, progress) but keeps the box; wrong answers still reset to box 1 | Repeating one word could reach box 5 in seconds and farm MASTER_1 | — |
| G7 | REVIEW_10 counts every review answer (also early ones): at most 20 EXP once — accepted | Simple, motivates practice | Count only due reviews if abused |
| G8 | Free talk "completed" = reached the end of the dialogue by answering; counted in `AiUsage.FreeTalksCompleted` (no transcripts) | Minimal data (§15) | — |
| G9 | Dashboard = `GET /players/me/dashboard` (level/EXP, quests completed/available, words learned/mastered, reviews, free talks, achievements) shown on top of the **P** screen + "ดูความสำเร็จ" list | Handoff §7 Progress: dashboard + achievements | Charts in a dedicated screen |
| G10 | Settings (**O**): text size (เล็ก/กลาง/ใหญ่/ใหญ่มาก = ×0.85/1/1.2/1.4 for every label of the dialogue panel) and Thai translation default; stored with PlayerPrefs on the device. Text mode is always available (no microphone needed) | §7 UX: adjustable text size, toggleable Thai help | Audio / subtitles settings with voice |
| G11 | Unity 6.7 UAL0010/UAL0013: static members marked **`[NoAutoStaticsCleanup]`** (`Unity.Scripting.LifecycleManagement`); a shim with the same attributes is compiled only into the .NET test projects | Project uses default domain reload; no behaviour change, no partial-class requirement | `[AutoStaticsCleanup]` if "Enter Play mode without domain reload" is enabled |
| G12 | Network interruption: `ApiRetryPolicy` — a **GET** failing with 0 / 502 / 503 / 504 is retried once after 1.5 s; POSTs are never retried automatically (server endpoints are idempotent anyway, but the player decides) | §15: network interruption; no double actions | Offline queue if needed |
