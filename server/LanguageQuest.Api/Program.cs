using LanguageQuest.Api.Health;
using LanguageQuest.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Errors are returned as RFC 7807 ProblemDetails (application/problem+json).
builder.Services.AddProblemDetails();

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApiHealthChecks();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.MapApiHealthEndpoints();

app.Run();

/// <summary>Entry point; public so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
