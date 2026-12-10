using LanguageQuest.Api.Auth;
using LanguageQuest.Api.Endpoints;
using LanguageQuest.Api.Health;
using LanguageQuest.Infrastructure;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Errors are returned as RFC 7807 ProblemDetails (application/problem+json).
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<LanguageQuest.Api.Errors.TransientFailureExceptionHandler>(); // DB down / timeout → 503 (Phase 8B)

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiHealthChecks();
builder.Services.AddApiAuth(builder.Configuration, builder.Environment);

var app = builder.Build();

// Development convenience: apply pending EF Core migrations at startup (Database:MigrateOnStartup).
// Never enabled outside Development; production uses the reviewed migration pipeline.
if (app.Environment.IsDevelopment() && app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
    if (pending.Count > 0)
    {
        app.Logger.LogInformation("Applying {Count} pending migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
        await db.Database.MigrateAsync();
    }
}

// Development convenience (MVP2 M2.1): import quest content files (content/<lang>/quests) after migrations.
// Invalid content stops the API with the list of problems, so it is never served half-imported.
if (app.Environment.IsDevelopment() && app.Configuration.GetValue("Content:ImportOnStartup", false))
{
    using var scope = app.Services.CreateScope();
    var importer = scope.ServiceProvider.GetRequiredService<LanguageQuest.Infrastructure.Content.ContentImporter>();
    var path = app.Configuration["Content:Path"];
    var root = string.IsNullOrWhiteSpace(path) ? LanguageQuest.Infrastructure.Content.ContentImporter.DefaultPath(app.Environment.ContentRootPath) : path;
    var report = await importer.ImportAsync(root, CancellationToken.None);
    if (!report.Succeeded)
    {
        throw new InvalidOperationException("Content import failed:\n" + string.Join("\n", report.Errors));
    }

    app.Logger.LogInformation("Content imported from {Root}: {Files} file(s), {Created} created, {Updated} updated, {Unchanged} unchanged.",
        root, report.Files, report.Created, report.Updated, report.Unchanged);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapApiHealthEndpoints();
app.MapV1Endpoints();

await app.RunAsync();

/// <summary>Entry point; public so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
