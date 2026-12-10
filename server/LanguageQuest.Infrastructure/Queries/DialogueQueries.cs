using LanguageQuest.Application.Common;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Domain.Languages;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Queries;

internal sealed partial class DialogueQueries(LanguageQuestDbContext db, ILogger<DialogueQueries> logger) : IDialogueQueries
{
    public async Task<Result<IReadOnlyList<NpcDto>>> GetNpcsAsync(NpcFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        var languageCode = string.IsNullOrWhiteSpace(filter.LanguageCode)
            ? Language.English
            : filter.LanguageCode.Trim().ToLowerInvariant();
        var locationCode = string.IsNullOrWhiteSpace(filter.LocationCode) ? null : filter.LocationCode.Trim().ToUpperInvariant();

        var language = await db.Languages
            .AsNoTracking()
            .Where(l => l.LanguageCode == languageCode)
            .Select(l => new { l.LanguageId, l.IsActive })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (language is not { IsActive: true })
        {
            return Error.Validation(new Dictionary<string, string[]>
            {
                ["languageCode"] = [language is null
                    ? $"Unknown language '{languageCode}'."
                    : $"Language '{languageCode}' is not available yet."],
            });
        }

        if (locationCode is not null
            && !await db.Locations.AsNoTracking().AnyAsync(l => l.LocationCode == locationCode && l.IsActive, cancellationToken).ConfigureAwait(false))
        {
            return new Error(ErrorType.NotFound, "location_not_found", $"Location '{locationCode}' does not exist.");
        }

        var query = db.Npcs.AsNoTracking().Where(n => n.IsActive && n.Location!.IsActive);
        if (locationCode is not null)
        {
            query = query.Where(n => n.Location!.LocationCode == locationCode);
        }

        var rows = await query
            .OrderBy(n => n.Location!.Zone!.SortOrder)
            .ThenBy(n => n.Location!.SortOrder)
            .ThenBy(n => n.SortOrder)
            .Select(n => new
            {
                n.NpcCode,
                n.DisplayName,
                n.Role,
                n.Location!.LocationCode,
                DefaultDialogueCode = db.Dialogues
                    .Where(d => d.NpcId == n.NpcId && d.LanguageId == language.LanguageId && d.IsActive)
                    .OrderBy(d => d.SortOrder)
                    .ThenBy(d => d.DialogueId)
                    .Select(d => d.DialogueCode)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<NpcDto> result =
            [.. rows.Select(r => new NpcDto(r.NpcCode, r.DisplayName, r.Role.ToString(), r.LocationCode, r.DefaultDialogueCode))];
        return Result<IReadOnlyList<NpcDto>>.Success(result);
    }

    public async Task<Result<DialogueDto>> GetDialogueAsync(string dialogueCode, CancellationToken cancellationToken)
    {
        var code = (dialogueCode ?? string.Empty).Trim().ToUpperInvariant();
        var notFound = new Error(ErrorType.NotFound, "dialogue_not_found", $"Dialogue '{code}' does not exist.");
        if (code.Length is 0 or > Domain.Npcs.Dialogue.CodeMaxLength)
        {
            return notFound;
        }

        var row = await db.Dialogues
            .AsNoTracking()
            .Where(d => d.DialogueCode == code && d.IsActive && d.Npc!.IsActive)
            .Select(d => new
            {
                d.DialogueCode,
                d.Title,
                d.Npc!.NpcCode,
                NpcName = d.Npc.DisplayName,
                d.LevelCode,
                d.Mode,
                d.ContentJson,
                LanguageCode = db.Languages.Where(l => l.LanguageId == d.LanguageId).Select(l => l.LanguageCode).First(),
                QuestCode = db.Quests.Where(q => q.QuestId == d.QuestId).Select(q => q.QuestCode).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return notFound;
        }

        var (content, errors) = DialogueContent.Parse(row.ContentJson);
        if (content is null)
        {
            // Bad content is a data bug: log it for the content team, never expose details to the client.
            LogInvalidContent(logger, row.DialogueCode, string.Join(" | ", errors));
            return new Error(ErrorType.Unavailable, "dialogue_unavailable", "This dialogue is temporarily unavailable.");
        }

        var dto = new DialogueDto(
            row.DialogueCode,
            row.Title,
            row.NpcCode,
            row.NpcName,
            row.LanguageCode,
            row.LevelCode.ToString(),
            row.Mode.ToString(),
            row.QuestCode,
            content.StartNodeId,
            [
                .. content.Nodes.Select(n => new DialogueNodeDto(
                    n.Id,
                    n.Text,
                    n.TranslationTh,
                    n.HintTh,
                    n.Next,
                    n.End,
                    [.. (n.Choices ?? []).Select(c => new DialogueChoiceDto(c.Id, c.Text, c.TranslationTh, c.Quality, c.FeedbackTh, c.Next))])),
            ]);
        return Result<DialogueDto>.Success(dto);
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Error, Message = "Dialogue {DialogueCode} has invalid content: {Errors}")]
    private static partial void LogInvalidContent(ILogger logger, string dialogueCode, string errors);
}
