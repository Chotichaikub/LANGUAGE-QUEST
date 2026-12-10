using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LanguageQuest.Application.Content;
using LanguageQuest.Domain.Common;
using LanguageQuest.Domain.Learning;
using LanguageQuest.Domain.Npcs;
using LanguageQuest.Domain.Quests;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LanguageQuest.Infrastructure.Content;

/// <summary>Configuration section "Content".</summary>
public sealed class ContentOptions
{
    public const string SectionName = "Content";

    /// <summary>Folder that contains &lt;lang&gt;/quests/**.json. Empty = the repository's "content" folder next to "server".</summary>
    public string? Path { get; set; }

    /// <summary>Development: import at API start-up (after migrations), like Database:MigrateOnStartup.</summary>
    public bool ImportOnStartup { get; set; }
}

/// <param name="Created">Quests inserted.</param>
/// <param name="Updated">Quests whose content changed (version increased).</param>
/// <param name="Unchanged">Quests whose file hash equals the stored one.</param>
/// <param name="Errors">Validation or import problems; when not empty nothing was written.</param>
public sealed record ContentImportReport(int Files, int Created, int Updated, int Unchanged, IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;
}

/// <summary>
/// Writes content files to the database (MVP2 M2.1). Steps: read + validate all files (nothing is written if any
/// file is invalid) → upsert quests by questId (renaming MVP1 rows via legacyCode) → sync steps by order →
/// replace prerequisites. A quest whose content changed must have a higher contentVersion. Idempotent:
/// importing the same files again changes nothing. One transaction.
/// M2.2: also NPCs (<c>&lt;lang&gt;/npcs.json</c>) and guided dialogues (<c>&lt;lang&gt;/dialogues/*.json</c>), upserted by
/// code, and the words of LearnVocabulary steps, added to the Vocabulary bank so they enter the review deck.
/// </summary>
public sealed partial class ContentImporter(LanguageQuestDbContext db, ILogger<ContentImporter> logger)
{
    public static string DefaultPath(string contentRoot)
    {
        // contentRoot = server/LanguageQuest.Api (API) or a test bin folder: walk up to the folder that has "content".
        var dir = new DirectoryInfo(contentRoot);
        while (dir is not null)
        {
            var candidate = System.IO.Path.Combine(dir.FullName, "content");
            if (Directory.Exists(candidate) && Directory.Exists(System.IO.Path.Combine(dir.FullName, "server"))) return candidate;
            dir = dir.Parent;
        }

        return System.IO.Path.GetFullPath(System.IO.Path.Combine(contentRoot, "..", "..", "content"));
    }

    /// <summary>Reads every quest file under <paramref name="root"/> (sorted, so results are stable).</summary>
    public static (List<(string Source, QuestContentFile File, string Hash)> Files, List<string> Errors) ReadFiles(string root)
    {
        var files = new List<(string, QuestContentFile, string)>();
        var errors = new List<string>();
        if (!Directory.Exists(root))
        {
            errors.Add($"content folder not found: {root}");
            return (files, errors);
        }

        foreach (var path in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
                     .Where(p => p.Replace('\\', '/').Contains("/quests/", StringComparison.Ordinal))
                     .Order(StringComparer.Ordinal))
        {
            var source = System.IO.Path.GetRelativePath(root, path).Replace('\\', '/');
            var bytes = File.ReadAllBytes(path);
            var (file, error) = QuestContentFile.Parse(Encoding.UTF8.GetString(bytes));
            if (file is null)
            {
                errors.Add($"{source}: {error}");
                continue;
            }

            if (!string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), file.QuestCode, StringComparison.Ordinal))
            {
                errors.Add($"{source}: file name must be {file.QuestCode}.json");
            }

            files.Add((source, file, Convert.ToHexString(SHA256.HashData(bytes))));
        }

        return (files, errors);
    }

    /// <summary>Reads <c>&lt;lang&gt;/npcs.json</c> (optional) and <c>&lt;lang&gt;/dialogues/*.json</c> under <paramref name="root"/>.</summary>
    public static ((string Source, NpcContentFile File)? Npcs, List<(string Source, DialogueContentFile File)> Dialogues, List<string> Errors) ReadWorldFiles(string root)
    {
        (string, NpcContentFile)? npcs = null;
        var dialogues = new List<(string, DialogueContentFile)>();
        var errors = new List<string>();
        if (!Directory.Exists(root)) return (npcs, dialogues, errors);

        foreach (var path in Directory.EnumerateFiles(root, "npcs.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var source = System.IO.Path.GetRelativePath(root, path).Replace('\\', '/');
            var (file, error) = NpcContentFile.Parse(File.ReadAllText(path, Encoding.UTF8));
            if (file is null) errors.Add($"{source}: {error}");
            else if (npcs is not null) errors.Add($"{source}: only one npcs.json is supported.");
            else npcs = (source, file);
        }

        foreach (var path in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
                     .Where(p => p.Replace('\\', '/').Contains("/dialogues/", StringComparison.Ordinal))
                     .Order(StringComparer.Ordinal))
        {
            var source = System.IO.Path.GetRelativePath(root, path).Replace('\\', '/');
            var (file, error) = DialogueContentFile.Parse(File.ReadAllText(path, Encoding.UTF8));
            if (file is null)
            {
                errors.Add($"{source}: {error}");
                continue;
            }

            if (!string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), file.DialogueCode, StringComparison.Ordinal))
            {
                errors.Add($"{source}: file name must be {file.DialogueCode}.json");
            }

            dialogues.Add((source, file));
        }

        return (npcs, dialogues, errors);
    }

    public async Task<ContentCatalog> CatalogAsync(CancellationToken cancellationToken) => new(
        (await db.Languages.AsNoTracking().Where(l => l.IsActive).Select(l => l.LanguageCode).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToHashSet(StringComparer.Ordinal),
        (await db.Locations.AsNoTracking().Select(l => new { l.LocationCode, l.Zone!.ZoneCode }).ToListAsync(cancellationToken).ConfigureAwait(false))
            .ToDictionary(l => l.LocationCode, l => l.ZoneCode, StringComparer.Ordinal),
        (await db.Npcs.AsNoTracking().Select(n => n.NpcCode).ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal),
        (await db.Dialogues.AsNoTracking().Select(d => d.DialogueCode).ToListAsync(cancellationToken).ConfigureAwait(false)).ToHashSet(StringComparer.Ordinal));

    public async Task<ContentImportReport> ImportAsync(string root, CancellationToken cancellationToken)
    {
        var (files, errors) = ReadFiles(root);
        var (npcFile, dialogueFiles, worldErrors) = ReadWorldFiles(root);
        errors.AddRange(worldErrors);
        var questList = files.Select(f => (f.Source, f.File)).ToList();
        var (worldIssues, catalog) = WorldContentValidator.Validate(npcFile, dialogueFiles, questList, await CatalogAsync(cancellationToken).ConfigureAwait(false));
        errors.AddRange(worldIssues.Select(i => i.ToString()));
        errors.AddRange(QuestContentValidator.Validate(questList, catalog).Select(i => i.ToString()));
        var (words, wordIssues) = QuestVocabulary.Collect(questList);
        errors.AddRange(wordIssues.Select(i => i.ToString()));
        if (errors.Count > 0) return Fail(files.Count, errors);

        var languages = await db.Languages.AsNoTracking().ToDictionaryAsync(l => l.LanguageCode, l => l.LanguageId, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
        var locations = await db.Locations.AsNoTracking().ToDictionaryAsync(l => l.LocationCode, l => l.LocationId, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);

        db.ChangeTracker.Clear();
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
            // SQL Server generates ids (identity). The in-memory test provider does not continue after seeded rows,
            // so there the importer numbers new rows itself.
            bool explicitIds = !db.Database.IsRelational();

            // NPCs first: dialogues and quests reference them.
            if (npcFile is { } npcContent)
            {
                var existingNpcs = await db.Npcs.ToDictionaryAsync(n => n.NpcCode, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
                int nextNpcId = existingNpcs.Count == 0 ? 1 : existingNpcs.Values.Max(n => n.NpcId) + 1;
                foreach (var entry in npcContent.File.Npcs)
                {
                    if (!existingNpcs.TryGetValue(entry.NpcCode, out var npc))
                    {
                        npc = Npc.Create(entry.NpcCode, explicitIds ? nextNpcId++ : 0);
                        db.Npcs.Add(npc);
                    }

                    npc.ApplyContent(entry.DisplayName, Enum.Parse<NpcRole>(entry.Role), locations[entry.LocationCode], entry.SortOrder);
                }

                await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            var quests = await db.Quests.Include(q => q.Steps).ToDictionaryAsync(q => q.QuestId, cancellationToken).ConfigureAwait(false);
            int created = 0, updated = 0, unchanged = 0;
            var problems = new List<string>();

            foreach (var (source, file, hash) in files)
            {
                quests.TryGetValue(file.QuestId, out var quest);
                var byCode = quests.Values.FirstOrDefault(q => q.QuestCode == file.QuestCode && q.QuestId != file.QuestId);
                if (byCode is not null)
                {
                    problems.Add($"{source}: questCode {file.QuestCode} already belongs to questId {byCode.QuestId}.");
                    continue;
                }

                if (quest is not null && quest.QuestCode != file.QuestCode && quest.QuestCode != file.LegacyCode && quest.LegacyCode != file.LegacyCode)
                {
                    problems.Add($"{source}: questId {file.QuestId} is {quest.QuestCode}; set legacyCode to rename it, or use a free questId.");
                    continue;
                }

                if (quest?.ContentHash == hash)
                {
                    unchanged++;
                    continue;
                }

                if (quest?.ContentHash is not null && file.ContentVersion <= quest.ContentVersion)
                {
                    problems.Add($"{source}: content changed but contentVersion is still {file.ContentVersion} (stored {quest.ContentVersion}); increase it.");
                    continue;
                }

                if (quest is null)
                {
                    quest = Quest.Create(file.QuestId, file.QuestCode);
                    db.Quests.Add(quest);
                    quests[file.QuestId] = quest;
                    created++;
                }
                else
                {
                    updated++;
                }

                quest.ApplyContent(Values(file, hash, languages[file.LanguageCode], locations[file.LocationCode]));
                SyncSteps(quest, file);
                LogQuest(logger, file.QuestCode, file.ContentVersion);
            }

            if (problems.Count > 0)
            {
                await tx.RollbackAsync(cancellationToken).ConfigureAwait(false);
                db.ChangeTracker.Clear();
                return Fail(files.Count, problems);
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Prerequisites: replace the whole set for the imported quests.
            var importedIds = files.Select(f => f.File.QuestId).ToHashSet();
            var idByCode = files.ToDictionary(f => f.File.QuestCode, f => f.File.QuestId, StringComparer.Ordinal);
            var existing = await db.QuestPrerequisites.Where(p => importedIds.Contains(p.QuestId)).ToListAsync(cancellationToken).ConfigureAwait(false);
            var wanted = files.SelectMany(f => f.File.Prerequisites.Select(r => (f.File.QuestId, Required: idByCode[r]))).ToHashSet();
            db.QuestPrerequisites.RemoveRange(existing.Where(p => !wanted.Contains((p.QuestId, p.RequiredQuestId))));
            foreach (var (questId, required) in wanted.Where(w => !existing.Any(p => p.QuestId == w.QuestId && p.RequiredQuestId == w.Required)))
            {
                db.QuestPrerequisites.Add(QuestPrerequisite.Create(questId, required));
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            // Dialogues (M2.2): linked to their quest and NPC by code.
            if (dialogueFiles.Count > 0)
            {
                var npcIds = await db.Npcs.AsNoTracking().ToDictionaryAsync(n => n.NpcCode, n => n.NpcId, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
                var existingDialogues = await db.Dialogues.ToDictionaryAsync(d => d.DialogueCode, StringComparer.Ordinal, cancellationToken).ConfigureAwait(false);
                int nextDialogueId = existingDialogues.Count == 0 ? 1 : existingDialogues.Values.Max(d => d.DialogueId) + 1;
                foreach (var (_, d) in dialogueFiles)
                {
                    if (!existingDialogues.TryGetValue(d.DialogueCode, out var dialogue))
                    {
                        dialogue = Dialogue.Create(d.DialogueCode, explicitIds ? nextDialogueId++ : 0);
                        db.Dialogues.Add(dialogue);
                    }

                    int? questId = d.QuestCode is null ? null : idByCode[d.QuestCode];
                    dialogue.ApplyContent(npcIds[d.NpcCode], languages["en"], questId, Enum.Parse<CefrLevel>(d.LevelCode), d.Title, d.GraphJson(), d.SortOrder);
                }
            }

            // Vocabulary bank (M2.2): words taught by quests; existing words are kept as they are.
            var bank = await db.VocabularyEntries.AsNoTracking().Select(v => new { v.Word, v.VocabularyId }).ToListAsync(cancellationToken).ConfigureAwait(false);
            var known = bank.Select(v => v.Word).ToHashSet(StringComparer.Ordinal);
            int nextWordId = bank.Count == 0 ? 1 : bank.Max(v => v.VocabularyId) + 1;
            foreach (var w in words.Where(w => !known.Contains(w.Word)))
            {
                db.VocabularyEntries.Add(Vocabulary.Create(languages[w.LanguageCode], w.Word, w.MeaningTh, w.Example, Enum.Parse<CefrLevel>(w.Level), w.Category,
                    explicitIds ? nextWordId++ : 0));
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
            db.ChangeTracker.Clear();
            return new ContentImportReport(files.Count, created, updated, unchanged, []);
        }).ConfigureAwait(false);
    }

    private ContentImportReport Fail(int files, List<string> errors)
    {
        foreach (var e in errors) LogError(logger, e);
        return new ContentImportReport(files, 0, 0, 0, errors);
    }

    private static QuestContentValues Values(QuestContentFile f, string hash, int languageId, int locationId) => new(
        f.QuestCode,
        f.LegacyCode,
        locationId,
        languageId,
        Enum.Parse<CefrLevel>(f.CefrReference),
        Enum.Parse<QuestType>(f.QuestType),
        f.Title,
        f.Description,
        f.Rewards.Exp,
        f.Rewards.Coins,
        f.SortOrder,
        IsActive: true,
        JsonSerializer.Serialize(f.Objectives),
        JsonSerializer.Serialize(f.Skills),
        JsonSerializer.Serialize(new { location = f.Scenario?.Location, npcRole = f.Scenario?.NpcRole, npcCode = f.Scenario?.NpcCode, context = f.Scenario?.Context }),
        f.EstimatedMinutes,
        f.EffectivePassScore,
        f.IsCheckpoint,
        f.ContentVersion,
        hash);

    /// <summary>Updates steps in place by order (player progress points at orders), adds new ones, removes extra ones.</summary>
    private void SyncSteps(Quest quest, QuestContentFile file)
    {
        var current = quest.Steps.ToDictionary(s => s.StepOrder);
        var steps = file.Steps.Select(ContentStepTypes.Read).Where(s => s is not null).Select(s => s!).ToList();
        foreach (var step in steps)
        {
            if (!current.TryGetValue(step.Order, out var row))
            {
                row = QuestStep.Create((quest.QuestId * 100) + step.Order, quest.QuestId, step.Order);
                db.Add(row);
            }

            row.ApplyContent(step.Id, Enum.Parse<QuestStepType>(step.StoredType), step.Instruction, step.ContentJson);
        }

        foreach (var extra in current.Values.Where(s => s.StepOrder > steps.Count))
        {
            db.Remove(extra);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Content: {QuestCode} v{Version} imported.")]
    private static partial void LogQuest(ILogger logger, string questCode, int version);

    [LoggerMessage(Level = LogLevel.Error, Message = "Content import: {Error}")]
    private static partial void LogError(ILogger logger, string error);
}
