using LanguageQuest.Application.Abstractions.Persistence;
using LanguageQuest.Application.Achievements;
using LanguageQuest.Application.Ai;
using LanguageQuest.Application.Auth;
using LanguageQuest.Application.Catalog;
using LanguageQuest.Application.Dialogues;
using LanguageQuest.Application.Learning;
using LanguageQuest.Application.Players;
using LanguageQuest.Application.Quests;
using LanguageQuest.Domain.Users;
using LanguageQuest.Infrastructure.Achievements;
using LanguageQuest.Infrastructure.Ai;
using LanguageQuest.Infrastructure.Auth;
using LanguageQuest.Infrastructure.Learning;
using LanguageQuest.Infrastructure.Persistence;
using LanguageQuest.Infrastructure.Queries;
using LanguageQuest.Infrastructure.Quests;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace LanguageQuest.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Configure(o => o.ConnectionString =
                configuration.GetConnectionString(DatabaseOptions.ConnectionStringName) ?? string.Empty)
            .Validate(o => !string.IsNullOrWhiteSpace(o.ConnectionString),
                $"Connection string 'ConnectionStrings:{DatabaseOptions.ConnectionStringName}' is missing. " +
                "Set it with 'dotnet user-secrets' or the environment variable " +
                $"'ConnectionStrings__{DatabaseOptions.ConnectionStringName}'.")
            .Validate(o => o.CommandTimeoutSeconds is >= 1 and <= 600,
                "Database:CommandTimeoutSeconds must be between 1 and 600.")
            .ValidateOnStart();

        services.AddDbContext<LanguageQuestDbContext>((sp, options) =>
        {
            var db = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;
            options.UseSqlServer(db.ConnectionString, sql =>
            {
                sql.CommandTimeout(db.CommandTimeoutSeconds);
                sql.MigrationsAssembly(typeof(LanguageQuestDbContext).Assembly.GetName().Name);
            });
        });

        services.AddScoped<IDatabaseConnectivity, DatabaseConnectivity>();

        // Auth: password hashing (ASP.NET Core Identity's PBKDF2 hasher) + JWT access tokens.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(JwtOptions.HasValidKey,
                $"'{JwtOptions.SectionName}:SigningKey' is missing or shorter than {JwtOptions.MinSigningKeyBytes} bytes. " +
                "Set it with 'dotnet user-secrets set \"Jwt:SigningKey\" \"<random 32+ chars>\"' or the environment variable 'Jwt__SigningKey'.")
            .Validate(o => o.AccessTokenMinutes is >= 1 and <= 1440, "Jwt:AccessTokenMinutes must be between 1 and 1440.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
                "Jwt:Issuer and Jwt:Audience are required.")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<JwtTokenIssuer>();
        services.AddScoped<IAuthService, AuthService>();

        // Read models for the API.
        services.AddScoped<IPlayerQueries, PlayerQueries>();
        services.AddScoped<ICatalogQueries, CatalogQueries>();
        services.AddScoped<IDialogueQueries, DialogueQueries>();

        // Quest engine (Phase 5).
        services.AddScoped<IQuestService, QuestService>();
        services.AddScoped<Content.ContentImporter>(); // MVP2: content files → database

        // Learning engine (Phase 6).
        services.AddScoped<ILearningService, LearningService>();

        // AI & voice gateway (Phase 7). Offline providers are always registered; a real provider is added the same
        // way (AddSingleton<IAiChatProvider, ...>) and selected with Ai:ChatProvider. Keys stay on the server.
        services.AddOptions<AiOptions>()
            .Bind(configuration.GetSection(AiOptions.SectionName))
            .Validate(AiOptions.IsValid, "Invalid 'Ai' settings (providers must be named, limits within range).")
            .ValidateOnStart();
        services.AddSingleton<IAiChatProvider, OfflineChatProvider>();
        services.AddSingleton<ISpeechToTextProvider, OfflineSpeechToTextProvider>();
        services.AddSingleton<ITextToSpeechProvider, OfflineTextToSpeechProvider>();
        services.AddSingleton<AiProviders>();
        services.AddSingleton<IAiStatusProvider>(sp => sp.GetRequiredService<AiProviders>());
        services.AddScoped<INpcChatService, NpcChatService>();
        services.AddScoped<IRolePlayService, RolePlayService>(); // MVP2 M2.5
        services.AddScoped<ISpeechService, SpeechService>();

        // Achievements & dashboard (Phase 8).
        services.AddScoped<IAchievementService, AchievementService>();
        return services;
    }
}
