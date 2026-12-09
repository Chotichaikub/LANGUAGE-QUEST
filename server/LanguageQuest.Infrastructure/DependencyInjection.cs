using LanguageQuest.Application.Abstractions.Persistence;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
        return services;
    }
}
