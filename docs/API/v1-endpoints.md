# API v1 – endpoints (Phase 2, 4, 5, 6, 7, 8, MVP2 M2.1–M2.3)

Base URL (dev): `https://localhost:7250`. JSON is camelCase. Errors are RFC 7807 `application/problem+json`
(validation errors: `400` with an `errors` object keyed by field name; every problem has a `code` extension).

**Any endpoint** may answer `503` with `code: "service_unavailable"` and a `Retry-After` header when the database or another dependency is temporarily down (Phase 8B). The request can be retried; the Unity client retries GETs once automatically.

| Method | Path | Auth | Success | Errors |
|---|---|---|---|---|
| GET | `/api/v1/health/live` | – | 200 | – |
| GET | `/api/v1/health/ready` | – | 200 | 503 |
| POST | `/api/v1/auth/register` | – (rate limited) | **201** `AuthResponse`, `Location: /api/v1/players/me` | 400, 409 `email_taken`, 429 |
| POST | `/api/v1/auth/login` | – (rate limited) | 200 `AuthResponse` | 400, 401 `invalid_credentials`, 429 |
| GET | `/api/v1/players/me` | Bearer | 200 `PlayerProfile` | 401, 404 `player_not_found` |
| GET | `/api/v1/languages` | – | 200 `Language[]` | – |
| GET | `/api/v1/world/zones` | – | 200 `Zone[]` (with `locations`) | – |
| GET | `/api/v1/quests?languageCode=en&zoneCode=CITY&levelCode=A1` | Bearer | 200 `QuestSummary[]` | 400 (bad filter / inactive language), 401 |
| GET | `/api/v1/quests/path` (M2.1) | Bearer | 200 `QuestPath` (A1…C1, quests with status, playable, missing prerequisites) | 401 |
| GET | `/api/v1/quests/{quest}` (id, code or MVP1 legacy code) | Bearer | 200 `QuestDetail` (steps **without answers**) | 401, 404 `quest_not_found`, 503 `quest_unavailable` |
| GET | `/api/v1/quests/{quest}/attempts` (M2.3) | Bearer | 200 `QuestAttempt[]` (every finished try: score, pass score, passed, mistakes, dimensions, content version) | 401, 404 `quest_not_found` |
| POST | `/api/v1/quests/{quest}/start` | Bearer | 200 `QuestDetail` (again = same state; a **Failed** quest starts a new try from step 1) | 409 `quest_locked` (level too low, or prerequisites missing: listed in the message) / `quest_already_completed`, 503 (no steps) |
| POST | `/api/v1/quests/{quest}/steps/{n or stepKey}/submit` | Bearer | 200 `StepResult` (`alreadyPassed` for retries) | 400 `validation_failed`, 404 `step_not_found`, 409 `quest_not_started` / `step_out_of_order` / `quest_already_completed` / `concurrent_update` |
| POST | `/api/v1/quests/{quest}/complete` | Bearer | 200 `QuestCompletion` (repeat = `alreadyCompleted: true`, no second reward) | 409 `quest_not_started` / `steps_incomplete` / `concurrent_update` |
| POST | `/api/v1/players/me/delete` (M2.7) body `{ password }` | Bearer (rate limited like sign-in) | 204 (account and all player data deleted) | 400 `validation_failed`, 401 / `password_incorrect`, 404 `player_not_found` |
| GET | `/api/v1/vocabulary?languageCode=en&levelCode=A1&category=Cafe` | – | 200 `Vocabulary[]` | 400 |
| GET | `/api/v1/learning/review?limit=10` | Bearer | 200 `ReviewQueue` (due words, 4 meaning options each) | 401 |
| POST | `/api/v1/learning/review` | Bearer | 200 `ReviewResult` | 400, 401, 404 `word_not_learned` |
| GET | `/api/v1/learning/progress` | Bearer | 200 `LearningProgress` | 401 |
| GET | `/api/v1/learning/recommendations` | Bearer | 200 `Recommendation[]` | 401 |
| GET | `/api/v1/npcs?locationCode=CITY_COFFEE_SHOP&languageCode=en` | – | 200 `Npc[]` (both filters optional) | 400 (inactive/unknown language), 404 `location_not_found` |
| GET | `/api/v1/dialogues/{dialogueCode}` | – | 200 `Dialogue` | 404 `dialogue_not_found`, 503 `dialogue_unavailable` (stored content invalid) |
| GET | `/api/v1/achievements` | Bearer | 200 `Achievement[]` (all active, with progress; earns any reached first) | 401, 404 `player_not_found` |
| GET | `/api/v1/players/me/dashboard` | Bearer | 200 `Dashboard` | 401, 404 `player_not_found` |
| GET | `/api/v1/ai/status` | – | 200 `AiStatus` | – |
| POST | `/api/v1/npcs/{npcCode}/chat` | Bearer (rate limited `Ai:PermitPerMinute`) | 200 `NpcChatResponse` | 400 `validation_failed`, 401, 404 `npc_not_found` / `dialogue_not_found`, 429 `ai_daily_limit`, 503 `dialogue_unavailable` |
| POST | `/api/v1/ai/conversations` (M2.5) body `{ questCode, stepKey? }` | Bearer (rate limited) | 200 `ConversationTurn` (first NPC line; an unfinished conversation of the step is replaced) | 400, 401, 404 `quest_not_found`, 409 `quest_not_started` / `not_a_roleplay_step` / `step_out_of_order` |
| POST | `/api/v1/ai/conversations/{id}/messages` (M2.5) body `{ text, clientMessageId? }` | Bearer (rate limited) | 200 `ConversationTurn` (same `clientMessageId` again = same answer, counted once) | 400 `validation_failed`, 401, 404 `conversation_not_found`, 409 `conversation_ended` / `conversation_closed` / `concurrent_update`, 429 `conversation_limit` / `ai_daily_limit` |
| POST | `/api/v1/speech/transcribe?languageCode=en` (body = raw audio, `Content-Type: audio/wav` / `audio/ogg` / `audio/webm` / `audio/mpeg`, max `Ai:MaxAudioBytes`) | Bearer (rate limited) | 200 `Transcription` | 400, 401, 429 `speech_daily_limit`, **503 `speech_unavailable`** (offline) |
| POST | `/api/v1/speech/synthesize` | Bearer (rate limited) | 200 audio file | 400, 401, 429 `speech_daily_limit`, **503 `speech_unavailable`** (offline) |


## Shapes

### MVP2 M2.5 role-play (RolePlay step)

```jsonc
// QuestStep of type "RolePlay": prompt = scenario, hintTh = goal, turnCount = number of NPC lines (answers stay on the server)
// ConversationTurn — the structured NPC response
{ "conversationId": "…", "questCode": "A1-HOME-002", "stepOrder": 7, "npcCode": "FAMILY_ANNA", "npcName": "Anna",
  "mode": "guided",            // guided (A1–A2: choices shown) | mixed (B1: choices after a miss) | free (B2–C1: typing; help after misses)
  "turn": 2, "turnCount": 3, "npcText": "How many brothers and sisters do you have?", "npcTextTh": "…", "hintTh": "…",
  "choices": ["…", "…", "…"], "outcome": "passed",   // start | passed | retry | missed (3 tries: modelAnswer shown) | flagged (safety)
  "turnPassed": true, "correctionTh": null, "modelAnswer": null, "scoreDimensions": [ { "name": "vocabulary", "score": 100 } ],
  "nextStepTh": "…", "safetyFlags": [],      // personal_info | contact_or_meeting | prompt_injection | unsafe_language | off_topic
  "ended": false, "passed": false, "source": "offline", "fallback": false, "remainingToday": 197 }
// When ended: POST /quests/{quest}/steps/{n}/submit with { "conversationId": "…" } → StepResult
// (passed when every line passed; score = average first try). 409 conversation_not_finished / conversation_used.
```

### MVP2 M2.3 assessment (additive)

```jsonc
// POST /quests/{quest}/complete — a try below passScore ends as "Failed" (no reward; start again to retry):
{ "questCode": "A1-CITY-001", "status": "Failed", "score": 60, "rewardExp": 0, "rewardCoins": 0, "alreadyCompleted": false,
  "passed": false, "passScore": 70, "attemptNumber": 1, "isCheckpoint": false,
  "dimensions": [{ "name": "taskCompletion", "score": 100 }, { "name": "reading", "score": 0 }],   // first tries of graded steps
  "strengthsTh": [], "tipsTh": ["ควรฝึก: การอ่าน ..."],
  "review": [{ "stepOrder": 3, "instruction": "Choose the most polite way to order.", "modelAnswer": "Can I have a small latte, please?" }] }
// complete again → the same result; steps/{n}/submit → 409 quest_failed until the quest is started again.
// Skills (learning/progress): Listening, Speaking, Reading, Writing, Vocabulary, Grammar, Pragmatics (GrammarVocabulary is split).
```

### MVP2 M2.1 additions (all additive; MVP1 clients keep working)

```jsonc
// QuestDetail gains: objectives[], skills[], scenario {location, npcRole, npcCode, context},
// estimatedMinutes, passScore, isCheckpoint, prerequisites[], missingPrerequisites[]
// QuestStep gains: stepKey, transcript (Listening), stimulusKey,
//   matchLeft [{id:"p1",text}] / matchRight [{id:"r1",text}] (MatchVocabulary, right side shuffled),
//   tiles [{id:"t1",text}] (ArrangeSentence, shuffled). Shuffles are stable per quest+step.
// SubmitStep gains: "matches": ["p1:r3", ...] (MatchVocabulary), "order": ["t4","t1",...] (ArrangeSentence)
// StepResult gains: "score": 0-100, "dimensions": [{ "name": "meaning", "score": 100 }, ...]
//   names: taskCompletion, meaning, vocabulary, grammar, pragmatics (no pronunciation from text)

// GET /quests/path
{ "levels": [ { "levelCode": "A1", "completed": 0, "total": 5, "quests": [
  { "questCode": "A1-HOME-001", "title": "Hello, Nice to Meet You", "levelCode": "A1", "zoneCode": "HOME",
    "npcRole": "Friend", "estimatedMinutes": 5, "rewardExp": 50, "rewardCoins": 10, "status": "Available",
    "playable": true, "isCheckpoint": false, "stepCount": 5, "score": null, "skills": ["Listening", "Speaking"],
    "missingPrerequisites": [] } ] }, { "levelCode": "A2", ... }, ..., { "levelCode": "C1", "completed": 0, "total": 0, "quests": [] } ] }
```

```jsonc
// POST /auth/register
{ "email": "oum@example.com", "password": "Passw0rd!", "displayName": "Oum", "characterName": "Oum" } // characterName optional
// rules: email valid & ≤256; password 8–128 chars with a letter and a digit; names: letters/digits/space/_/- (displayName ≤50, characterName ≤30)

// AuthResponse
{ "accessToken": "eyJ...", "tokenType": "Bearer", "expiresAtUtc": "2026-12-10T07:00:00+00:00",
  "userId": "0193...", "playerId": "0193...", "displayName": "Oum" }

// PlayerProfile
{ "playerId": "...", "userId": "...", "email": "oum@example.com", "displayName": "Oum", "characterName": "Oum",
  "avatarConfig": null, "playerLevel": 1, "totalExp": 0, "coins": 0,
  "languages": [ { "languageCode": "en", "languageName": "English", "currentLevel": "A1", "learningXp": 0 } ] }

// Zone
{ "zoneCode": "CITY", "zoneName": "City", "description": "...", "requiredLevel": 1,
  "locations": [ { "locationCode": "CITY_COFFEE_SHOP", "locationName": "Coffee Shop", "assetKey": "Locations/City/CoffeeShop" } ] }

// QuestSummary — status: Locked | Available | InProgress | Completed | Failed (for the caller)
{ "questId": 5, "questCode": "CITY-001", "title": "Order Coffee", "description": "...", "languageCode": "en",
  "levelCode": "A1", "questType": "Story", "zoneCode": "CITY", "locationCode": "CITY_COFFEE_SHOP",
  "rewardExp": 50, "rewardCoins": 10, "status": "Available" }

// Npc (Phase 4)
{ "npcCode": "BARISTA", "displayName": "Mia", "role": "Shopkeeper", "locationCode": "CITY_COFFEE_SHOP",
  "defaultDialogueCode": "DLG-CITY-001-ORDER" }

// Dialogue (Phase 4) — guided conversation graph. quality: best | ok | poor (practice feedback only)
{ "dialogueCode": "DLG-CITY-001-ORDER", "title": "Order Coffee", "npcCode": "BARISTA", "npcName": "Mia",
  "languageCode": "en", "levelCode": "A1", "mode": "Guided", "questCode": "CITY-001", "startNodeId": "greet",
  "nodes": [
    { "id": "greet", "text": "Hi! Welcome to Bean There. What can I get for you?", "translationTh": "...", "hintTh": "...",
      "next": null, "end": false,
      "choices": [ { "id": "a", "text": "Can I have a latte, please?", "translationTh": "...", "quality": "best",
                     "feedbackTh": "...", "next": "size" } ] },
    { "id": "bye", "text": "Thank you! ...", "translationTh": "...", "hintTh": null, "next": null, "end": true, "choices": [] } ] }

// QuestDetail (Phase 5) — step fields depend on stepType; answers are never included
{ "questId": 5, "questCode": "CITY-001", "title": "Order Coffee", "status": "InProgress", "currentStepOrder": 3,
  "mistakeCount": 1, "score": null, "canComplete": false, "rewardExp": 50, "rewardCoins": 10, ...,
  "steps": [ { "stepOrder": 1, "stepType": "Dialogue", "instruction": "...", "npcCode": "BARISTA", "dialogueCode": "DLG-CITY-001-ORDER", "words": [], "options": [], ... },
             { "stepOrder": 3, "stepType": "MultipleChoice", "question": "...", "options": [ { "id": "a", "text": "..." } ], "hintTh": "..." },
             { "stepOrder": 4, "stepType": "Speaking", "prompt": "Order a large coffee to go.", "allowTextFallback": true } ] }

// POST .../steps/{n}/submit — send the field the step needs
{ "completed": true }            // Dialogue, Vocabulary
{ "optionId": "b" }              // MultipleChoice
{ "text": "Can I have ..." }     // Speaking (typed fallback), Writing
// StepResult
{ "stepOrder": 3, "passed": false, "alreadyPassed": false, "feedbackTh": "ยังไม่ถูก: ...", "sampleAnswer": null,
  "currentStepOrder": 3, "mistakeCount": 1, "canComplete": false }

// QuestCompletion
{ "questCode": "CITY-001", "status": "Completed", "score": 90, "rewardExp": 50, "rewardCoins": 10,
  "alreadyCompleted": false, "leveledUp": false,
  "player": { "playerLevel": 1, "totalExp": 50, "coins": 10, "expForNextLevel": 100 } }
// PlayerProfile now also has "expForNextLevel".

// Phase 6 – learning
// Vocabulary
{ "vocabularyId": 1, "word": "latte", "pronunciation": "ลา-เต้", "meaningTh": "ลาเต้ (กาแฟใส่นม)",
  "exampleSentence": "Can I have a latte, please?", "audioUrl": null, "levelCode": "A1", "category": "Cafe" }
// ReviewQueue — the item has no meaning; the right one is among the options
{ "dueCount": 5, "nextDueAt": "2026-12-10T10:00:00Z",
  "items": [ { "vocabularyId": 4, "word": "to go", "pronunciation": "ทู โกว", "exampleSentence": "...", "box": 1,
               "nextReviewAt": "...", "options": [ { "vocabularyId": 2, "meaningTh": "เล็ก" }, { "vocabularyId": 4, "meaningTh": "ใส่แก้วกลับบ้าน" }, ... ] } ] }
// POST /learning/review
{ "vocabularyId": 4, "chosenVocabularyId": 4 }
// ReviewResult
{ "vocabularyId": 4, "correct": true, "word": "to go", "meaningTh": "ใส่แก้วกลับบ้าน", "exampleSentence": "...",
  "box": 2, "masteryScore": 25, "nextReviewAt": "2026-12-12T10:00:00Z" }
// LearningProgress — score = average of the last 20 measurements; attempts 0 = no data
{ "skills": [ { "skill": "Listening", "score": 100, "attempts": 1 }, ... 5 skills ],
  "vocabulary": { "learned": 5, "mastered": 0, "due": 5 },
  "recentMistakes": [ { "mistakeType": "Politeness", "count": 1 }, { "mistakeType": "Grammar", "count": 0 }, ... ] }
// Recommendation — kind: Review | Quest
{ "kind": "Quest", "questCode": "CITY-001", "title": "Order Coffee", "reasonTh": "ทำเควสต์ที่ค้างไว้ให้จบ", "skill": null }

// Phase 7 – AI & voice (offline by default)
// AiStatus
{ "chatProvider": "offline", "chatMode": "scripted", "speechToTextAvailable": false, "textToSpeechAvailable": false,
  "dailyChatLimit": 200, "maxMessageLength": 200 }
// POST /npcs/BARISTA/chat — start (greeting, free): no nodeId (null or "")
{ "message": "", "nodeId": "", "dialogueCode": "" }
// then answer the node you got back
{ "message": "Can I have a latte, please?", "nodeId": "greet" }
// NpcChatResponse — quality null + understood false = not understood (the NPC repeats the question)
{ "npcCode": "BARISTA", "npcName": "Mia", "dialogueCode": "DLG-CITY-001-ORDER",
  "reply": "Sure! What size would you like? Small or large?", "replyTh": "ได้เลยค่ะ ...", "nodeId": "size",
  "ended": false, "understood": true, "quality": "best", "feedbackTh": "สุภาพและเป็นธรรมชาติมาก!",
  "hintTh": "เลือกขนาด: ...", "suggestions": [ "Small, please." ], "source": "offline", "fallback": false, "remainingToday": 199 }
// POST /speech/synthesize
{ "text": "Hello", "languageCode": "en" }
// Transcription
{ "text": "can i have a latte", "source": "<provider>", "remainingToday": 99 }

// Phase 8 – achievements & dashboard
// Achievement — current is capped at target
{ "code": "REVIEW_10", "name": "Review Habit", "nameTh": "ขยันทบทวน", "descriptionTh": "ทบทวนคำศัพท์ครบ 10 ครั้ง", "rewardExp": 20,
  "criterion": "ReviewsAnswered", "target": 10, "current": 2, "earned": false, "earnedAt": null }
// Dashboard
{ "characterName": "Oum", "player": { "playerLevel": 2, "totalExp": 130, "coins": 10, "expForNextLevel": 250 },
  "questsCompleted": 1, "questsAvailable": 2, "wordsLearned": 5, "wordsMastered": 0, "reviewsAnswered": 10,
  "freeTalksCompleted": 1, "achievementsEarned": 5, "achievementsTotal": 6 }
// QuestCompletion, ReviewResult and NpcChatResponse now also have:
"newAchievements": [ { "code": "FIRST_QUEST", "name": "First Quest", "nameTh": "เควสต์แรก", "descriptionTh": "ทำเควสต์สำเร็จ 1 เควสต์", "rewardExp": 20 } ]
```
