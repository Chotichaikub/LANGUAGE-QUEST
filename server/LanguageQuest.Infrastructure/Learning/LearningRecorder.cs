using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace LanguageQuest.Infrastructure.Learning;

/// <summary>
/// Adds learning records for a checked quest step to the current unit of work, so they are saved in the
/// same transaction as the quest progress (never one without the other).
/// </summary>
internal static class LearningRecorder
{
    public static async Task RecordQuestStepAsync(
        LanguageQuestDbContext db,
        Guid playerId,
        int languageId,
        int questId,
        int stepOrder,
        string stepType,
        QuestStepContent content,
        bool passed,
        string? answer,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var skills = LearningRules.SkillsFor(stepType);
        foreach (var skill in skills)
        {
            db.PlayerProgressRecords.Add(PlayerProgress.Record(playerId, languageId, skill, passed ? 100 : 0, LearningSource.Quest, nowUtc));
        }

        if (!passed)
        {
            db.PlayerMistakes.Add(PlayerMistake.Create(
                playerId,
                LearningRules.MistakeFor(stepType, content.MistakeType),
                skills.Count > 0 ? skills[0] : SkillType.GrammarVocabulary,
                LearningSource.Quest,
                questId,
                stepOrder,
                vocabularyId: null,
                answer,
                nowUtc));
            return;
        }

        // A passed vocabulary step introduces its words into the player's review deck.
        if (stepType == "Vocabulary" && content.Words is { Count: > 0 } words)
        {
            var texts = words.Select(w => w.Word.Trim().ToLowerInvariant()).Distinct().ToList();
            var ids = await db.VocabularyEntries
                .Where(v => v.LanguageId == languageId && v.IsActive && texts.Contains(v.Word))
                .Select(v => v.VocabularyId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            var known = await db.PlayerVocabularies
                .Where(pv => pv.PlayerId == playerId && ids.Contains(pv.VocabularyId))
                .Select(pv => pv.VocabularyId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (var id in ids.Except(known))
            {
                db.PlayerVocabularies.Add(PlayerVocabulary.Introduce(playerId, id, nowUtc));
            }
        }
    }
}
