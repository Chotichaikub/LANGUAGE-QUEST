using LanguageQuest.Application.Auth;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class AuthValidatorTests
{
    [Theory]
    [InlineData("oum@example.com", "Passw0rd!", "Oum", null)]
    [InlineData("  oum@example.co.th ", "abcdefg1", "อุ้ม", "อุ้ม_Hero-1")]
    public void Accepts_valid_registration(string email, string password, string displayName, string? characterName) =>
        Assert.Empty(AuthValidator.ValidateRegister(new RegisterRequest(email, password, displayName, characterName)));

    [Theory]
    [InlineData(null, "email")]
    [InlineData("no-at-sign", "email")]
    [InlineData("a@localhost", "email")]
    [InlineData("Name <a@example.com>", "email")]
    public void Rejects_bad_email(string? email, string field) =>
        Assert.Contains(field, AuthValidator.ValidateRegister(new RegisterRequest(email, "Passw0rd!", "Oum")).Keys);

    [Theory]
    [InlineData("short1")]
    [InlineData("onlyletters")]
    [InlineData("12345678")]
    public void Rejects_weak_password(string password) =>
        Assert.Contains("password", AuthValidator.ValidateRegister(new RegisterRequest("a@example.com", password, "Oum")).Keys);

    [Fact]
    public void Rejects_too_long_display_name() =>
        Assert.Contains("displayName", AuthValidator.ValidateRegister(
            new RegisterRequest("a@example.com", "Passw0rd!", new string('x', 51))).Keys);
}
