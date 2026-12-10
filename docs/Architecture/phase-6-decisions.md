# Phase 6 – Learning engine: technical decisions

Scope per handoff §17: *vocabulary, grammar, answer evaluation, progress and review*; details from §6
(5 skills, mistakes per player and type, spaced repetition with NextReviewAt, quest recommendations).

| # | Decision | Why | Revisit |
|---|---|---|---|
| I1 | Tables from §10 Phase B: **`Vocabulary`**, **`PlayerVocabulary`**, **`PlayerProgress`**; plus **`PlayerMistakes`** (not in §10, agreed before implementation) | §6 asks for mistakes per player and type; weak areas need them | `Conversations` / `ConversationMessages` / achievements in Phases 7–8 |
| I2 | **5-box Leitner** spaced repetition: correct → next box, wrong → box 1; wait 1/2/4/8/16 days; mastery = (box − 1) × 25. New words are due immediately (first review right after the quest) | Easy to explain to players and test; good enough for MVP | SM-2 / FSRS if retention data justifies it |
| I3 | Words enter a player's deck when a quest **Vocabulary** step is passed; matched to the bank by text (bank stores lower-case words) | Content stays in quest data; one bank for review and future lessons | Word ids in step content when content tooling exists |
| I4 | Every server-checked quest answer writes skill measurements (100 pass / 0 fail) **in the same transaction** as quest progress. Mapping: Dialogue → Listening + Reading, Vocabulary / MultipleChoice → Grammar & Vocabulary, Speaking (typed for now) → Speaking, Writing → Writing | Progress can never disagree with quest state | Listening/Reading from dedicated steps; Speaking from real audio (Phase 7) |
| I5 | Skill score = average of the **last 20** measurements; "no data" = 0 attempts | Recent ability, not lifetime average | Weighting by difficulty |
| I6 | Mistake type comes from the step content (`"mistakeType"`, e.g. CITY-001 step 3 = Politeness) or defaults by step type (MultipleChoice → Grammar, Listening → Comprehension, else Vocabulary). Only the answer text is stored (max 300 chars) | Data-driven, minimal personal data (§15) | — |
| I7 | Guided NPC dialogues (Phase 4) are **not** recorded — they are checked on the client and are practice | Only server-checked answers count | Server-side dialogue scoring if needed |
| I8 | Review cards are multiple choice: the word (+ IPA, example as hint) and 4 Thai meanings, checked by the server. Option ids are vocabulary ids, so a modified client could pick the right one — acceptable because reviews give **no EXP/coins** | Simple, honest learning signal; no reward to farm | Opaque option tokens if reviews ever give rewards |
| I9 | Recommendations: due reviews first; then unlocked, not completed quests **that have steps**, in-progress first, then those training the weakest skill; max 3; completed quests are never re-recommended | §6: target weak areas without locking players into one lesson | Variety rules once more quests have content |
| I10 | Unity: review (**R**) and progress (**P**) reuse the dialogue box via `DialogueController.OpenSystemConversation`; skill bars drawn with ASCII (`[####----]`) so any font renders them | One UI and input model; no new art | Dashboard screen with real charts in Phase 8 |
| I11 | Linked Unity files start with `#nullable disable` | They are also compiled by the .NET test projects (nullable enabled); Unity ignores the directive | — |
| I12 | `Vocabulary.Pronunciation` holds a **Thai reading** (e.g. latte → ลา-เต้), not IPA | Players read Thai; the Sarabun UI font has no IPA symbols (ɪ ː ɔ ɡ ʊ ʌ ʒ rendered with a fallback font and looked broken) | IPA as an extra field with an IPA-capable font, plus audio (AudioUrl) |
| I13 | Development only: the API applies pending migrations at startup (`Database:MigrateOnStartup`, set in `appsettings.Development.json`); `scripts/start-api.cmd` starts it with a double-click | Local testing without terminal steps (the developer approves, Claude drives Unity/GitHub Desktop) | Never in Production: reviewed migration scripts |
