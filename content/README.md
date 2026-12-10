# Quest content (MVP2)

`content/<lang>/quests/<CEFR>/<QUEST-CODE>.json` — one file per quest, the source of truth for quests and steps.

- Contract: `schemaVersion: 1` (see `docs/MVP2/M2.1-decisions.md` and `QuestContentFile` / `QuestContentValidator`).
- **Change a file → increase `contentVersion`** (the importer refuses changed content with the same version).
- `status: "planned"` = listed on the Quest Board, no steps yet; `"ready"` = playable.
- Validated by unit tests and CI; imported at API start-up in Development (`Content:ImportOnStartup`).
- Step types: `GuidedDialogue`/`DialogueChoice`, `LearnVocabulary`, `ReadAndAnswer`, `ListenAndSelect`, `SpeakResponse`,
  `WriteResponse`, `MatchVocabulary`, `ArrangeSentence` (`RolePlay`, `Reflection`, `Review` come in later phases).
