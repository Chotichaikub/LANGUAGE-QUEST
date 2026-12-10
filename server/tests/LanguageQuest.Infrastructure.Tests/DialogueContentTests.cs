using LanguageQuest.Application.Dialogues;

namespace LanguageQuest.Infrastructure.Tests;

public sealed class DialogueContentTests
{
    private const string Valid = """
        {"startNodeId":"q","nodes":[
          {"id":"q","text":"Where are you from?","translationTh":"คุณมาจากไหน","choices":[
            {"id":"a","text":"I'm from Thailand.","quality":"best","feedbackTh":"ดีมาก","next":"bye"},
            {"id":"b","text":"Twenty.","quality":"poor","feedbackTh":"ลองอีกครั้ง","next":"q"}]},
          {"id":"bye","text":"Nice!","end":true}]}
        """;

    [Fact]
    public void Valid_content_parses()
    {
        var (content, errors) = DialogueContent.Parse(Valid);

        Assert.Empty(errors);
        Assert.NotNull(content);
        Assert.Equal("q", content.StartNodeId);
        Assert.Equal(2, content.Nodes.Count);
        Assert.Equal("best", content.Nodes[0].Choices![0].Quality);
    }

    [Theory]
    [InlineData(null, "empty")]
    [InlineData("not json", "Invalid JSON")]
    [InlineData("""{"startNodeId":"x","nodes":[]}""", "At least one node")]
    [InlineData("""{"startNodeId":"missing","nodes":[{"id":"a","text":"Hi","end":true}]}""", "startNodeId 'missing'")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","end":true},{"id":"a","text":"Again","end":true}]}""", "Duplicate node id 'a'")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi"}]}""", "exactly one of: choices, next, end")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","next":"b","end":true},{"id":"b","text":"x","end":true}]}""", "exactly one of")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","next":"nowhere"}]}""", "next 'nowhere'")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"","end":true}]}""", "text is required")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a b","text":"Hi","end":true}]}""", "invalid")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","choices":[{"id":"1","text":"Ok","quality":"great","next":"a"}]}]}""", "quality must be one of")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","choices":[{"id":"1","text":"Ok","quality":"ok","next":"a"}]}]}""", "at least one choice with quality 'best'")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","choices":[{"id":"1","text":"Ok","quality":"best","next":"zzz"}]}]}""", "next 'zzz'")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","choices":[{"id":"1","text":"Ok","quality":"best","next":"a"}]}]}""", "No end node is reachable")]
    [InlineData("""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","end":true,"extra":1}]}""", "Invalid JSON")]
    public void Invalid_content_is_rejected_with_a_reason(string? json, string expectedFragment)
    {
        var (content, errors) = DialogueContent.Parse(json);

        Assert.Null(content);
        Assert.Contains(errors, e => e.Contains(expectedFragment, StringComparison.Ordinal));
    }

    [Fact]
    public void Too_long_text_is_rejected()
    {
        var longText = new string('x', DialogueContent.MaxTextLength + 1);
        var (_, errors) = DialogueContent.Parse($$"""{"startNodeId":"a","nodes":[{"id":"a","text":"{{longText}}","end":true}]}""");

        Assert.Contains(errors, e => e.Contains("longer than", StringComparison.Ordinal));
    }

    [Fact]
    public void More_than_four_choices_are_rejected()
    {
        var choices = string.Join(",", Enumerable.Range(1, 5).Select(i => $$"""{"id":"c{{i}}","text":"x","quality":"best","next":"e"}"""));
        var (_, errors) = DialogueContent.Parse($$"""{"startNodeId":"a","nodes":[{"id":"a","text":"Hi","choices":[{{choices}}]},{"id":"e","text":"Bye","end":true}]}""");

        Assert.Contains(errors, e => e.Contains("more than 4 choices", StringComparison.Ordinal));
    }
}
