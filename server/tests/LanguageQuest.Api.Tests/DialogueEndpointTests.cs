using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Dialogues;

namespace LanguageQuest.Api.Tests;

public sealed class DialogueEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _anonymous;

    public DialogueEndpointTests() => _anonymous = _factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _anonymous.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Npcs_are_public_and_ordered_by_world()
    {
        var npcs = await _anonymous.GetFromJsonAsync<List<NpcDto>>("/api/v1/npcs", Ct);

        Assert.NotNull(npcs);
        // M2.2: NPCs come from content/en/npcs.json too; ordered by world (zone, location, NPC order).
        Assert.Equal(37, npcs.Count); // M2.4: +11 B1–B2 NPCs, M2.6: +5 C1 NPCs, world: +4
        Assert.Equal(new[] { "FRIEND_SAM", "FAMILY_ANNA", "ROOMMATE_KEN", "TEACHER_KIM" }, npcs.Take(4).Select(n => n.NpcCode));
        var barista = npcs.Single(n => n.NpcCode == "BARISTA");
        Assert.Equal("Mia", barista.DisplayName);
        Assert.Equal("Shopkeeper", barista.Role);
        Assert.Equal("CITY_COFFEE_SHOP", barista.LocationCode);
        Assert.Equal("DLG-CITY-001-ORDER", barista.DefaultDialogueCode);
    }

    [Fact]
    public async Task Npcs_can_be_filtered_by_location_case_insensitively()
    {
        var npcs = await _anonymous.GetFromJsonAsync<List<NpcDto>>("/api/v1/npcs?locationCode=city_coffee_shop", Ct);

        Assert.Equal("BARISTA", Assert.Single(npcs!).NpcCode);
    }

    [Fact]
    public async Task Location_filter_returns_only_the_npcs_of_that_location()
    {
        // Since M2.4 every location has an NPC; the meeting room has Victor (B2) and Maya (C1 executive).
        var npcs = await _anonymous.GetFromJsonAsync<List<NpcDto>>("/api/v1/npcs?locationCode=OFFICE_MEETING_ROOM", Ct);

        Assert.Equal([("STAKEHOLDER_VICTOR", "Stakeholder"), ("EXEC_MAYA", "Executive")], npcs!.Select(n => (n.NpcCode, n.Role)));
    }

    [Fact]
    public async Task Unknown_location_is_404()
    {
        var response = await _anonymous.GetAsync("/api/v1/npcs?locationCode=MOON_BASE", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("location_not_found", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ja", "not available yet")]
    [InlineData("xx", "Unknown language")]
    public async Task Inactive_or_unknown_language_is_400(string language, string message)
    {
        var response = await _anonymous.GetAsync($"/api/v1/npcs?languageCode={language}", Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("DLG-HOME-001-HELLO", "FRIEND_SAM", "A1-HOME-001", 3)]
    [InlineData("DLG-CITY-001-ORDER", "BARISTA", "A1-CITY-001", 5)]
    public async Task Every_seeded_dialogue_is_served_as_a_valid_graph(string code, string npc, string quest, int nodeCount)
    {
        var dialogue = await _anonymous.GetFromJsonAsync<DialogueDto>($"/api/v1/dialogues/{code}", Ct);

        Assert.NotNull(dialogue);
        Assert.Equal(npc, dialogue.NpcCode);
        Assert.Equal(quest, dialogue.QuestCode);
        Assert.Equal("en", dialogue.LanguageCode);
        Assert.Equal("Guided", dialogue.Mode);
        Assert.Equal(nodeCount, dialogue.Nodes.Count);
        Assert.Contains(dialogue.Nodes, n => n.Id == dialogue.StartNodeId);
        Assert.Contains(dialogue.Nodes, n => n.End);
        Assert.All(dialogue.Nodes.SelectMany(n => n.Choices), c => Assert.False(string.IsNullOrWhiteSpace(c.FeedbackTh)));
        Assert.All(dialogue.Nodes, n => Assert.False(string.IsNullOrWhiteSpace(n.TranslationTh)));
    }

    [Fact]
    public async Task Order_coffee_starts_with_the_barista_greeting_and_a_polite_best_choice()
    {
        var dialogue = await _anonymous.GetFromJsonAsync<DialogueDto>("/api/v1/dialogues/dlg-city-001-order", Ct);

        var start = dialogue!.Nodes.Single(n => n.Id == dialogue.StartNodeId);
        Assert.StartsWith("Hi! Welcome to Bean There", start.Text, StringComparison.Ordinal);
        Assert.Contains(start.Choices, c => c.Quality == "best" && c.Text.Contains("please", StringComparison.Ordinal));
        Assert.Contains(start.Choices, c => c.Quality == "poor" && c.Next == start.Id);
    }

    [Fact]
    public async Task Unknown_dialogue_is_404()
    {
        var response = await _anonymous.GetAsync("/api/v1/dialogues/DLG-NOPE", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("dialogue_not_found", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Json_uses_camel_case_for_the_unity_client()
    {
        var json = await _anonymous.GetStringAsync("/api/v1/dialogues/DLG-HOME-001-HELLO", Ct);

        Assert.Contains("\"startNodeId\":\"hello\"", json, StringComparison.Ordinal);
        Assert.Contains("\"translationTh\":", json, StringComparison.Ordinal);
        Assert.Contains("\"feedbackTh\":", json, StringComparison.Ordinal);
    }
}
