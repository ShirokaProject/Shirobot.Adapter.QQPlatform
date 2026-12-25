using System.Text.Json;
using ShiroBot.Adapter.QQPlatform.Protocol;
using ShiroBot.Adapter.QQPlatform.Protocol.Mapping;
using ShiroBot.Adapter.QQPlatform.Wire;
using ShiroBot.SDK.Models;
using Xunit;

namespace ShiroBot.QQPlatform.Tests;

public sealed class IncomingArkTests
{
    [Theory]
    [InlineData("tuwen")]
    [InlineData("feed")]
    [InlineData("map")]
    [InlineData("contact_card")]
    [InlineData("video_share")]
    [InlineData("music_together")]
    [InlineData("picture")]
    [InlineData("future_card")]
    public void PreservesCompleteCardPayload(string kind)
    {
        using var json = JsonDocument.Parse($$$"""
            {"id":"card","group_openid":"group","author":{"member_openid":"member"},"message_type":3,
             "ark_data":{"ark_type":"{{{kind}}}","ark_name":"Card","prompt":"Open card",
               "fields":{"jump_url":"https://example.org/card","extra":{"value":42}},"future":true}}
            """);
        var message = Translate(json);
        var raw = Assert.IsType<RawSegment>(Assert.Single(message.Segments));
        Assert.Equal(kind, raw.Kind);
        Assert.Equal("qq-official", raw.Platform);
        Assert.Equal(json.RootElement.GetProperty("ark_data").GetRawText(),
            Assert.IsType<JsonElement>(raw.Payload).GetRawText());
    }

    [Fact]
    public void MapsNestedCardsButKeepsQuotedCardsOutOfCurrentMessage()
    {
        using var json = JsonDocument.Parse("""
            {"id":"card","group_openid":"group","author":{"member_openid":"member"},"message_type":101,
             "msg_elements":[{"message_type":101,"msg_elements":[
               {"message_type":3,"ark_data":{"ark_type":"feed"}},
               {"message_type":103,"msg_elements":[{"message_type":3,"ark_data":{"ark_type":"video_share"}}]}
             ]}]}
            """);
        var raw = Assert.IsType<RawSegment>(Assert.Single(Translate(json).Segments));
        Assert.Equal("feed", raw.Kind);
    }

    [Fact]
    public void PreservesCardOnlyQuote()
    {
        using var json = JsonDocument.Parse("""
            {"id":"reply","group_openid":"group","author":{"member_openid":"member"},"message_type":103,
             "msg_elements":[{"message_type":3,"ark_data":{"ark_type":"picture","fields":{"preview":"https://example.org/image"}}}]}
            """);
        Assert.DoesNotContain(Translate(json).Segments, segment => segment is RawSegment);
        var envelope = QQIncomingMessageParser.Parse(json.RootElement);
        var raw = Assert.IsType<RawSegment>(Assert.Single(Assert.Single(envelope.Blocks).Segments));
        Assert.Equal("picture", raw.Kind);
    }

    private static MessageEvent Translate(JsonDocument json) => Assert.IsType<MessageEvent>(
        QQEventTranslator.Translate(new GatewayPayload(0, json.RootElement, 1, "GROUP_MESSAGE_CREATE", null), "bot"));
}
