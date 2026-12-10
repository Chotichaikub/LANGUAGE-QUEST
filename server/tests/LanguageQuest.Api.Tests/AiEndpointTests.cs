using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using LanguageQuest.Application.Ai;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageQuest.Api.Tests;

/// <summary>Phase 7: AI gateway (NPC free talk) and speech endpoints, offline by default, with fake providers for the plug-in paths.</summary>
public sealed class AiEndpointTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ApiFactory Factory(Dictionary<string, string>? settings = null, Action<IServiceCollection>? services = null) =>
        new(builder =>
        {
            foreach (var (key, value) in settings ?? []) builder.UseSetting(key, value);
            if (services is not null) builder.ConfigureTestServices(services);
        });

    private static async Task<NpcChatResponse> Chat(HttpClient client, string npc, string? message, string? nodeId)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/npcs/{npc}/chat", new NpcChatRequest(message, nodeId, null), Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<NpcChatResponse>(Ct))!;
    }

    [Fact]
    public async Task Status_reports_offline_scripted_mode_without_voice()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var status = await client.GetFromJsonAsync<AiStatusDto>("/api/v1/ai/status", Ct);
        Assert.Equal(new AiStatusDto("offline", "scripted", false, false, 200, 200), status);
    }

    [Fact]
    public async Task Free_talk_with_Mia_follows_the_scenario_to_the_end()
    {
        using var factory = new ApiFactory();
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var start = await Chat(client, "barista", null, null);
            Assert.Equal("BARISTA", start.NpcCode);
            Assert.Equal("DLG-CITY-001-ORDER", start.DialogueCode);
            Assert.Equal("greet", start.NodeId);
            Assert.Equal(200, start.RemainingToday); // greeting is free
            Assert.Equal("offline", start.Source);
            Assert.NotEmpty(start.Suggestions);

            var lost = await Chat(client, "BARISTA", "what time is it", start.NodeId);
            Assert.False(lost.Understood);
            Assert.Equal("greet", lost.NodeId);
            Assert.StartsWith(ScenarioMatcher.NotUnderstoodPrefix, lost.Reply, StringComparison.Ordinal);
            Assert.Equal(199, lost.RemainingToday);

            var rude = await Chat(client, "BARISTA", "Give me latte", lost.NodeId);
            Assert.True(rude.Understood);
            Assert.Equal("poor", rude.Quality);
            Assert.Equal("greet", rude.NodeId);
            Assert.False(string.IsNullOrEmpty(rude.FeedbackTh));

            var order = await Chat(client, "BARISTA", "Can I have a latte please?", rude.NodeId);
            Assert.Equal(("best", "size"), (order.Quality, order.NodeId));
            Assert.StartsWith("Sure! What size", order.Reply, StringComparison.Ordinal);
            Assert.False(string.IsNullOrEmpty(order.ReplyTh));

            var size = await Chat(client, "BARISTA", "small please", order.NodeId);
            var place = await Chat(client, "BARISTA", "to go please", size.NodeId);
            var pay = await Chat(client, "BARISTA", "here you are", place.NodeId);
            Assert.True(pay.Ended);
            Assert.Equal("bye", pay.NodeId);
            Assert.Empty(pay.Suggestions);
            Assert.Equal(194, pay.RemainingToday);
        }
    }

    [Fact]
    public async Task Chat_validates_input_and_needs_a_signed_in_player()
    {
        using var factory = new ApiFactory();
        using (var anonymous = factory.CreateClient())
        {
            var response = await anonymous.PostAsJsonAsync("/api/v1/npcs/BARISTA/chat", new NpcChatRequest("hi", null, null), Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            await AssertProblem(client, "BARISTA", new NpcChatRequest("  ", "greet", null), HttpStatusCode.BadRequest, "validation_failed");
            await AssertProblem(client, "BARISTA", new NpcChatRequest(new string('a', 201), "greet", null), HttpStatusCode.BadRequest, "validation_failed");
            await AssertProblem(client, "BARISTA", new NpcChatRequest("hi", "no-such-node", null), HttpStatusCode.BadRequest, "validation_failed");
            await AssertProblem(client, "NOBODY", new NpcChatRequest(null, null, null), HttpStatusCode.NotFound, "npc_not_found");
            await AssertProblem(client, "BARISTA", new NpcChatRequest(null, null, "DLG-HOME-001-HELLO"), HttpStatusCode.NotFound, "dialogue_not_found"); // Sam's, not Mia's
        }
    }

    [Fact]
    public async Task Daily_limit_returns_429()
    {
        using var factory = Factory(new() { ["Ai:DailyChatLimit"] = "2" });
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            Assert.Equal(1, (await Chat(client, "BARISTA", "hello", "greet")).RemainingToday);
            Assert.Equal(0, (await Chat(client, "BARISTA", "hello", "greet")).RemainingToday);
            await AssertProblem(client, "BARISTA", new NpcChatRequest("hello", "greet", null), HttpStatusCode.TooManyRequests, "ai_daily_limit");
            Assert.Equal(0, (await Chat(client, "BARISTA", null, null)).RemainingToday); // greeting still works
        }
    }

    [Fact]
    public async Task A_configured_provider_phrases_the_reply_but_the_scenario_decides_the_next_node()
    {
        var fake = new FakeChatProvider { Reply = _ => "  Sure thing!\nSmall   or large?  " };
        using var factory = Factory(new() { ["Ai:ChatProvider"] = "Fake" }, s => s.AddSingleton<IAiChatProvider>(fake));
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var status = await client.GetFromJsonAsync<AiStatusDto>("/api/v1/ai/status", Ct);
            Assert.Equal(("fake", "ai"), (status!.ChatProvider, status.ChatMode));

            var start = await Chat(client, "BARISTA", null, null);
            Assert.Equal("offline", start.Source); // greeting is always scripted (free)
            Assert.Equal(0, fake.Calls);

            var turn = await Chat(client, "BARISTA", "Can I have a latte, please?", "greet");
            Assert.Equal("Sure thing! Small or large?", turn.Reply);
            Assert.Equal(("fake", false, "size"), (turn.Source, turn.Fallback, turn.NodeId));
            Assert.Equal("Can I have a latte, please?", fake.LastContext!.PlayerMessage);
            Assert.StartsWith("Sure! What size", fake.LastContext.ScriptedReply, StringComparison.Ordinal);
            Assert.Equal("Mia", fake.LastContext.NpcName);
        }
    }

    [Fact]
    public async Task Long_provider_replies_are_cut()
    {
        var fake = new FakeChatProvider { Reply = _ => new string('x', 1000) };
        using var factory = Factory(new() { ["Ai:ChatProvider"] = "Fake" }, s => s.AddSingleton<IAiChatProvider>(fake));
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var turn = await Chat(client, "BARISTA", "hello", "greet");
            Assert.Equal(301, turn.Reply.Length); // 300 + "…"
        }
    }

    [Theory]
    [InlineData("throw")]
    [InlineData("empty")]
    [InlineData("slow")]
    public async Task Provider_failures_fall_back_to_the_scripted_reply(string failure)
    {
        var fake = new FakeChatProvider
        {
            Reply = failure switch
            {
                "throw" => _ => throw new HttpRequestException("provider down"),
                "empty" => _ => "   ",
                _ => null,
            },
            Delay = failure == "slow" ? TimeSpan.FromSeconds(30) : TimeSpan.Zero,
        };
        using var factory = Factory(new() { ["Ai:ChatProvider"] = "Fake", ["Ai:TimeoutSeconds"] = "1" }, s => s.AddSingleton<IAiChatProvider>(fake));
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var turn = await Chat(client, "BARISTA", "Can I have a latte, please?", "greet");
            Assert.Equal(("offline", true, "size"), (turn.Source, turn.Fallback, turn.NodeId));
            Assert.StartsWith("Sure! What size", turn.Reply, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("Fake")] // registered but not available (no key)
    public async Task Unknown_or_unavailable_providers_mean_offline(string provider)
    {
        var fake = new FakeChatProvider { Available = false };
        using var factory = Factory(new() { ["Ai:ChatProvider"] = provider }, s => s.AddSingleton<IAiChatProvider>(fake));
        using var client = factory.CreateClient();
        var status = await client.GetFromJsonAsync<AiStatusDto>("/api/v1/ai/status", Ct);
        Assert.Equal(("offline", "scripted"), (status!.ChatProvider, status.ChatMode));
    }

    [Fact]
    public async Task Speech_is_unavailable_offline()
    {
        using var factory = new ApiFactory();
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            using var audio = new ByteArrayContent([1, 2, 3]);
            audio.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
            var stt = await client.PostAsync("/api/v1/speech/transcribe", audio, Ct);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, stt.StatusCode);
            Assert.Contains("speech_unavailable", await stt.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

            var tts = await client.PostAsJsonAsync("/api/v1/speech/synthesize", new SynthesizeRequest("Hello", "en"), Ct);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, tts.StatusCode);
        }
    }

    [Fact]
    public async Task Speech_providers_plug_in_with_validation_and_quotas()
    {
        var stt = new FakeSpeechToText();
        var tts = new FakeTextToSpeech();
        using var factory = Factory(
            new() { ["Ai:SpeechToTextProvider"] = "Fake", ["Ai:TextToSpeechProvider"] = "Fake", ["Ai:DailyTextToSpeechCharacters"] = "10", ["Ai:MaxAudioBytes"] = "10000" },
            s =>
            {
                s.AddSingleton<ISpeechToTextProvider>(stt);
                s.AddSingleton<ITextToSpeechProvider>(tts);
            });
        var (client, _) = await factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        {
            var status = await client.GetFromJsonAsync<AiStatusDto>("/api/v1/ai/status", Ct);
            Assert.True(status!.SpeechToTextAvailable && status.TextToSpeechAvailable);

            using (var audio = new ByteArrayContent([1, 2, 3]))
            {
                audio.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                var ok = await client.PostAsync("/api/v1/speech/transcribe?languageCode=en", audio, Ct);
                var text = await ok.Content.ReadFromJsonAsync<TranscriptionDto>(Ct);
                Assert.Equal(("can i have a latte", "fake", 99), (text!.Text, text.Source, text.RemainingToday));
                Assert.Equal(3, stt.LastBytes);
            }

            using (var wrongType = new ByteArrayContent([1]))
            {
                wrongType.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
                Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/speech/transcribe", wrongType, Ct)).StatusCode);
            }

            using (var tooBig = new ByteArrayContent(new byte[20_000]))
            {
                tooBig.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/speech/transcribe", tooBig, Ct)).StatusCode);
            }

            var spoken = await client.PostAsJsonAsync("/api/v1/speech/synthesize", new SynthesizeRequest("Hello", null), Ct);
            Assert.Equal("audio/mpeg", spoken.Content.Headers.ContentType!.MediaType);
            Assert.Equal([9, 9], await spoken.Content.ReadAsByteArrayAsync(Ct));

            var over = await client.PostAsJsonAsync("/api/v1/speech/synthesize", new SynthesizeRequest("Hello again", null), Ct);
            Assert.Equal(HttpStatusCode.TooManyRequests, over.StatusCode); // 5 + 11 > 10 characters
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/speech/synthesize", new SynthesizeRequest(" ", null), Ct)).StatusCode);
        }
    }

    private static async Task AssertProblem(HttpClient client, string npc, NpcChatRequest request, HttpStatusCode status, string code)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/npcs/{npc}/chat", request, Ct);
        Assert.Equal(status, response.StatusCode);
        Assert.Contains($"\"code\":\"{code}\"", await response.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    private sealed class FakeChatProvider : IAiChatProvider
    {
        public Func<NpcChatContext, string>? Reply { get; init; } = c => c.ScriptedReply;

        public TimeSpan Delay { get; init; }

        public bool Available { get; init; } = true;

        public int Calls { get; private set; }

        public NpcChatContext? LastContext { get; private set; }

        public string Name => "Fake";

        public bool IsAvailable => Available;

        public async Task<string> ReplyAsync(NpcChatContext context, CancellationToken cancellationToken)
        {
            Calls++;
            LastContext = context;
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay, cancellationToken);
            return Reply!(context);
        }
    }

    private sealed class FakeSpeechToText : ISpeechToTextProvider
    {
        public int LastBytes { get; private set; }

        public string Name => "Fake";

        public bool IsAvailable => true;

        public Task<string> TranscribeAsync(byte[] audio, string contentType, string languageCode, CancellationToken cancellationToken)
        {
            LastBytes = audio.Length;
            return Task.FromResult(" can i have a latte ");
        }
    }

    private sealed class FakeTextToSpeech : ITextToSpeechProvider
    {
        public string Name => "Fake";

        public bool IsAvailable => true;

        public Task<SynthesizedAudio> SynthesizeAsync(string text, string languageCode, CancellationToken cancellationToken) =>
            Task.FromResult(new SynthesizedAudio([9, 9], "audio/mpeg"));
    }
}
