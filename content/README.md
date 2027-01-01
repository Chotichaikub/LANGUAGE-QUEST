# Quest content (MVP2)

`content/<lang>/quests/<CEFR>/<QUEST-CODE>.json` — one file per quest, the source of truth for quests and steps.

- Contract: `schemaVersion: 1` (see `docs/MVP2/M2.1-decisions.md` and `QuestContentFile` / `QuestContentValidator`).
- **Change a file → increase `contentVersion`** (the importer refuses changed content with the same version).
- `status: "planned"` = listed on the Quest Board, no steps yet; `"ready"` = playable.
- Validated by unit tests and CI; imported at API start-up in Development (`Content:ImportOnStartup`).
- Step types: `GuidedDialogue`/`DialogueChoice`, `LearnVocabulary`, `ReadAndAnswer`, `ListenAndSelect`, `SpeakResponse`,
  `WriteResponse`, `MatchVocabulary`, `ArrangeSentence`, `RolePlay` (M2.5: `npcCode`, `scenario`, `goalTh`, `turns[]` each with `npcLine`, `npcLineTh`, `hintTh`, `choices` (2–4, at least one passes and one does not), `requiredConcepts`, `acceptedAnswers`, `sampleAnswer`; `closingLine`). `Reflection` and `Review` come later.

## NPCs and dialogues (M2.2)

- `content/<lang>/npcs.json`: every NPC (code, name, role, location). Upserted by `npcCode`; renaming in place is fine.
- `content/<lang>/dialogues/<DIALOGUE-CODE>.json`: the guided conversation of a quest's `GuidedDialogue` step.
  - The graph (`startNodeId`, `nodes`, choices `best`/`ok`/`poor` with Thai feedback) is the same contract the game plays.
  - The dialogue's `questCode` and `npcCode` must match the step that uses it.
- Words in `LearnVocabulary` steps are added to the vocabulary bank automatically (lower case; existing words are kept),
  so a passed vocabulary step puts them into the player's review deck (R).
- Review sheet for editors: `python tools/content_review.py` → `docs/MVP2/content-review.md`.
