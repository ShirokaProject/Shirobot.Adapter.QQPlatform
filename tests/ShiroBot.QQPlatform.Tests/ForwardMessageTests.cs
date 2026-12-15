using System.Text.Json;
using ShiroBot.Adapter.QQPlatform.Protocol;
using ShiroBot.Adapter.QQPlatform.Wire;
using ShiroBot.Model.QQ;
using ShiroBot.SDK.Models;
using Xunit;

namespace ShiroBot.QQPlatform.Tests;

public sealed class ForwardMessageTests
{
    [Theory]
    [InlineData("GROUP_MESSAGE_CREATE")]
    [InlineData("C2C_MESSAGE_CREATE")]
    public void PreservesEveryReportNodeInOrderIncludingDuplicatesAndImageOnlyNodes(string eventType)
    {
        var blocks = Enumerable.Range(1, 12).Select(i => i % 3 == 0
            ? $"=== 消息 {i} ===\n[发送者] 乙\n[附件1] 类型:图片 文件名:test.png 尺寸:1880x986 大小:1KB URL:https://example.org/image.png?token={i}"
            : $"=== 消息 {i} ===\n[消息内容] 重复正文\n第二行\n[发送者] 甲");
        var report = "[群聊的聊天记录]\n" + string.Join("\n\n", blocks);
        var message = Translate(eventType, JsonSerializer.Serialize(new
        {
            id = "forward-event",
            author = new { member_openid = "member-1", user_openid = "user-1" },
            group_openid = "group-1",
            message_type = 102,
            content = report
        }));

        var nodes = GetNodes(message);
        Assert.Equal(12, nodes.Length);
        Assert.Equal(Enumerable.Range(1, 12).Select(i => i % 3 == 0 ? "乙" : "甲"),
            nodes.Select(node => node.SenderName));
        for (var i = 0; i < nodes.Length; i++)
        {
            var segment = Assert.Single(nodes[i].Segments);
            if ((i + 1) % 3 == 0)
            {
                var image = Assert.IsType<QIncomingImage>(segment);
                Assert.Equal($"https://example.org/image.png?token={i + 1}", image.TempUrl);
                Assert.Equal(1880, image.Width);
                Assert.Equal(986, image.Height);
            }
            else
                Assert.Equal("重复正文\n第二行", Assert.IsType<QIncomingText>(segment).Text);
            Assert.Null(nodes[i].MessageId);
        }

        Assert.Empty(message.Segments.OfType<TextSegment>());
        Assert.Equal(report, Assert.IsType<JsonElement>(message.Raw).GetProperty("content").GetString());
        Assert.Null(message.GetQuote());
    }

    [Fact]
    public void UsesStructuredElementsWithoutAppendingDuplicateTopLevelReport()
    {
        var message = Translate("GROUP_MESSAGE_CREATE", """
            {
                "id":"forward-event", "author":{"member_openid":"member-1"}, "group_openid":"group-1",
                "message_type":102, "content":"[群聊的聊天记录]\n=== 消息 1 ===\n[消息内容] 预览\n[发送者] 甲",
                "msg_elements":[
                    {"id":"inner-1","author":{"username":"甲"},"content":"原文","timestamp":"2026-12-14T03:00:00Z"},
                    {"author":{"member_nickname":"乙"},"attachments":[{"content_type":"image/png","url":"https://example.org/media.png","width":80,"height":60}]}
                ]
            }
            """);

        var nodes = GetNodes(message);
        Assert.Equal(2, nodes.Length);
        Assert.Equal("inner-1", nodes[0].MessageId);
        Assert.Equal("甲", nodes[0].SenderName);
        Assert.Equal(DateTimeOffset.Parse("2026-12-14T03:00:00Z"), nodes[0].Time);
        Assert.Equal("原文", Assert.IsType<QIncomingText>(Assert.Single(nodes[0].Segments)).Text);
        Assert.Equal("乙", nodes[1].SenderName);
        Assert.Equal("https://example.org/media.png",
            Assert.IsType<QIncomingImage>(Assert.Single(nodes[1].Segments)).TempUrl);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(103)]
    public void LeavesOtherMessageTypesAsText(int type)
    {
        var message = Translate("GROUP_MESSAGE_CREATE", JsonSerializer.Serialize(new
        {
            id = "text-event",
            author = new { member_openid = "member-1" },
            group_openid = "group-1",
            message_type = type,
            content = "=== 消息 1 ===\n[消息内容] 普通文本\n[发送者] 甲"
        }));
        Assert.Empty(message.Segments.OfType<RawSegment>());
        Assert.Contains("普通文本", message.GetPlainText());
    }

    [Fact]
    public void KeepsTextWhenTheRecordHasNoDecodableNodes()
    {
        var message = Translate("GROUP_MESSAGE_CREATE", """
            {"id":"forward-event","author":{"member_openid":"member-1"},"group_openid":"group-1","message_type":102,"content":"[群聊的聊天记录]"}
            """);
        Assert.Empty(message.Segments.OfType<RawSegment>());
        Assert.Equal("[群聊的聊天记录]", message.GetPlainText());
    }

    private static QForwardedIncomingMessage[] GetNodes(MessageEvent message)
    {
        var forward = Assert.Single(message.Segments.OfType<RawSegment>());
        Assert.Equal("qq-official", forward.Platform);
        Assert.Equal("forward", forward.Kind);
        return Assert.IsType<QForwardedIncomingMessage[]>(forward.Payload);
    }

    private static MessageEvent Translate(string eventType, string json)
    {
        using var document = JsonDocument.Parse(json);
        return Assert.IsType<MessageEvent>(QQEventTranslator.Translate(
            new GatewayPayload(0, document.RootElement, 1, eventType, "event-1"), "bot-1"));
    }
}
