using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ShiroBot.Adapter.QQPlatform.Wire;
using ShiroBot.Model.QQ;
using ShiroBot.SDK.Models;

namespace ShiroBot.Adapter.QQPlatform.Protocol.Mapping;

/// <summary>Maps QQ Open Platform's inline chat records without inventing a queryable forward ID.</summary>
internal static partial class QQForwardMapper
{
    public static RawSegment? TryMap(QQIncomingMessage message)
    {
        if (message.MessageType != 102) return null;
        var nodes = new List<QForwardedIncomingMessage>();
        foreach (var element in message.MessageElements ?? [])
        {
            if (element is null) continue;
            var report = ParseReport(element.Content);
            if (report.Count > 0)
            {
                nodes.AddRange(report);
                continue;
            }

            var segments = new List<QIncomingSegment>();
            if (!string.IsNullOrWhiteSpace(element.Content) && !IsTitle(element.Content.Trim()))
                segments.Add(new QIncomingText(element.Content));
            foreach (var attachment in element.Attachments ?? [])
                if (attachment is not null && ToMedia(attachment) is { } media)
                    segments.Add(media);
            if (segments.Count == 0 && string.IsNullOrWhiteSpace(element.Author?.Username)) continue;
            nodes.Add(new QForwardedIncomingMessage
            {
                MessageId = element.Id,
                SenderName = element.Author?.Username ?? element.Author?.MemberNickname,
                AvatarUrl = element.Author?.Avatar,
                Time = DateTimeOffset.TryParse(element.Timestamp, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var time) ? time : default,
                Segments = segments.ToArray()
            });
        }

        // Some deliveries put the entire report in top-level content instead of individual wire elements.
        // Do not combine both representations of the same forward.
        if (nodes.Count == 0) nodes = ParseReport(message.Content);
        return nodes.Count == 0 ? null : new RawSegment(QQEventTranslator.Platform, "forward", nodes.ToArray());
    }

    private static List<QForwardedIncomingMessage> ParseReport(string? content)
    {
        var nodes = new List<QForwardedIncomingMessage>();
        if (string.IsNullOrWhiteSpace(content)) return nodes;
        using var reader = new StringReader(content);
        var active = false;
        var readingText = false;
        string? sender = null;
        var text = new StringBuilder();
        var attachments = new List<QIncomingSegment>();
        while (reader.ReadLine() is { } raw)
        {
            var line = raw.TrimStart();
            if (MessageHeader().IsMatch(line))
            {
                Flush();
                active = true;
                continue;
            }

            if (!active) continue;
            if (line.StartsWith("[消息内容]", StringComparison.Ordinal))
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(line["[消息内容]".Length..].TrimStart());
                readingText = true;
            }
            else if (line.StartsWith("[发送者]", StringComparison.Ordinal))
            {
                sender = line["[发送者]".Length..].Trim();
                readingText = false;
            }
            else if (AttachmentLine().Match(line) is { Success: true } match)
            {
                readingText = false;
                var size = ImageDimensions().Match(match.Groups["details"].Value);
                _ = int.TryParse(size.Groups["width"].Value, out var width);
                _ = int.TryParse(size.Groups["height"].Value, out var height);
                var mime = match.Groups["kind"].Value switch
                {
                    "图片" => "image/",
                    "语音" or "音频" => "audio/",
                    "视频" => "video/",
                    _ => null
                };
                if (ToMedia(new QQAttachment
                    {
                        Url = match.Groups["url"].Value,
                        FileName = match.Groups["name"].Value.Trim(),
                        ContentType = mime,
                        Width = width,
                        Height = height
                    }) is { } segment)
                    attachments.Add(segment);
            }
            else if (readingText)
                text.Append('\n').Append(raw);
        }
        Flush();
        return nodes;

        void Flush()
        {
            if (!active) return;
            var body = text.ToString().TrimEnd();
            if (sender is not null || body.Length > 0 || attachments.Count > 0)
            {
                var segments = new List<QIncomingSegment>();
                if (body.Length > 0) segments.Add(new QIncomingText(body));
                segments.AddRange(attachments);
                nodes.Add(new QForwardedIncomingMessage { SenderName = sender, Segments = segments.ToArray() });
            }
            text.Clear();
            attachments.Clear();
            sender = null;
            readingText = false;
        }
    }

    private static bool IsTitle(string text) => text is "[群聊的聊天记录]" or "[聊天记录]" or "[单聊的聊天记录]";

    private static QIncomingSegment? ToMedia(QQAttachment attachment)
    {
        var url = attachment.VoiceWavUrl ?? attachment.Url;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return null;
        var mime = attachment.ContentType ?? string.Empty;
        if (mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return new QIncomingImage(string.Empty, url!) { Width = attachment.Width ?? 0, Height = attachment.Height ?? 0 };
        if (mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            return new QIncomingRecord(string.Empty, url!);
        if (mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return new QIncomingVideo(string.Empty, url!) { Width = attachment.Width ?? 0, Height = attachment.Height ?? 0 };
        // QIncomingFile has no URL field; use the received URL as a resource reference.
        return new QIncomingFile(url!, attachment.FileName ?? string.Empty, attachment.Size ?? 0);
    }

    [GeneratedRegex(@"^=== 消息 [0-9]+ ===\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex MessageHeader();

    [GeneratedRegex(@"^\[附件[0-9]+\]\s*类型:(?<kind>\S+)\s+文件名:(?<name>.*?)(?<details>(?:\s+(?:尺寸|大小):.*?)?)\s+URL:(?<url>\S+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex AttachmentLine();

    [GeneratedRegex(@"(?:^|\s)尺寸:(?<width>[0-9]+)[xX×](?<height>[0-9]+)(?:\s|$)", RegexOptions.CultureInvariant)]
    private static partial Regex ImageDimensions();
}
