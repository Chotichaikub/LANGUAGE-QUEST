using System.Net;
using System.Net.Http.Json;
using LanguageQuest.Application.Auth;
using LanguageQuest.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LanguageQuest.Api.Tests;

/// <summary>MVP2 M2.7 privacy: a player can delete the account and every row of their data.</summary>
public sealed class PrivacyEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Deleting_the_account_removes_all_player_data_and_keeps_other_players()
    {
        var email = $"delete-{Guid.NewGuid():N}@example.com";
        var (client, auth) = await _factory.CreateAuthenticatedClientAsync(email, Ct);
        var (other, otherAuth) = await _factory.CreateAuthenticatedClientAsync(cancellationToken: Ct);
        using (client)
        using (other)
        {
            // Some data everywhere: quests, attempts, words, achievements, a role-play conversation.
            await QuestPlayer.ReachRolePlayAsync(client, "A1-HOME-002", Ct);
            Assert.True((await client.PostAsJsonAsync("/api/v1/ai/conversations", new LanguageQuest.Application.Ai.StartConversationRequest("A1-HOME-002", null), Ct)).IsSuccessStatusCode);
            await QuestPlayer.CompleteAsync(other, "A1-HOME-001", Ct);

            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/v1/players/me/delete", new DeleteAccountRequest(""), Ct)).StatusCode);
            var wrong = await client.PostAsJsonAsync("/api/v1/players/me/delete", new DeleteAccountRequest("not-my-password"), Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            Assert.Contains("password_incorrect", await wrong.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);

            var deleted = await client.PostAsJsonAsync("/api/v1/players/me/delete", new DeleteAccountRequest("Passw0rd!"), Ct);
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

            await using (var scope = _factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<LanguageQuestDbContext>();
                var me = auth.PlayerId;
                Assert.False(await db.Users.AnyAsync(u => u.UserId == auth.UserId, Ct));
                Assert.False(await db.Players.AnyAsync(p => p.PlayerId == me, Ct));
                Assert.False(await db.PlayerLanguages.AnyAsync(l => l.PlayerId == me, Ct));
                Assert.False(await db.PlayerQuests.AnyAsync(q => q.PlayerId == me, Ct));
                Assert.False(await db.QuestAttempts.AnyAsync(a => a.PlayerId == me, Ct));
                Assert.False(await db.RewardTransactions.AnyAsync(r => r.PlayerId == me, Ct));
                Assert.False(await db.PlayerVocabularies.AnyAsync(v => v.PlayerId == me, Ct));
                Assert.False(await db.PlayerMistakes.AnyAsync(m => m.PlayerId == me, Ct));
                Assert.False(await db.PlayerProgressRecords.AnyAsync(p => p.PlayerId == me, Ct));
                Assert.False(await db.AiUsages.AnyAsync(u => u.PlayerId == me, Ct));
                Assert.False(await db.AiConversations.AnyAsync(c => c.PlayerId == me, Ct));
                Assert.False(await db.PlayerAchievements.AnyAsync(a => a.PlayerId == me, Ct));
                Assert.Empty(await db.PlayerQuestSteps.Where(s => !db.PlayerQuests.Any(q => q.PlayerQuestId == s.PlayerQuestId)).ToListAsync(Ct));

                // The other player is untouched.
                Assert.True(await db.PlayerQuests.AnyAsync(q => q.PlayerId == otherAuth.PlayerId, Ct));
                Assert.True(await db.Users.AnyAsync(u => u.UserId == otherAuth.UserId, Ct));
            }

            // The old token no longer reaches player data; the login is gone; the e-mail can register again.
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/players/me", Ct)).StatusCode);
            using var anonymous = _factory.CreateClient();
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, "Passw0rd!"), Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await anonymous.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(email, "Passw0rd!", "Again"), Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/players/me/delete", new DeleteAccountRequest("Passw0rd!"), Ct)).StatusCode);
        }
    }
}
