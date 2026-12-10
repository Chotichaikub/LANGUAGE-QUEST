namespace LanguageQuest.Api.Tests;

/// <summary>
/// Tests that make the API host fail during startup. WebApplicationFactory intercepts host
/// creation process-wide, so these run alone (not in parallel with other test classes).
/// </summary>
[CollectionDefinition(nameof(HostStartupCollection), DisableParallelization = true)]
public sealed class HostStartupCollection;
