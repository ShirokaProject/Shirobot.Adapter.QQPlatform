using System.Text.Json;
using ShiroBot.Adapter.QQPlatform.Wire;
using ShiroBot.Model.QQ;
using ShiroBot.SDK.Models;

namespace ShiroBot.Adapter.QQPlatform.Protocol.Mapping;

internal static class QQIncomingArkMapper
{
    internal const int QuoteMessageType = 103;

    public static RawSegment? ToSegment(JsonElement ark)
    {
        if (ark.ValueKind != JsonValueKind.Object) return null;

        var kind = ark.TryGetProperty("ark_type", out var type) && type.ValueKind == JsonValueKind.String
            ? type.GetString()
            : null;
        if (kind is "miniapp")
            return new RawSegment(QQEventTranslator.Platform, "light_app",
                new QIncomingLightApp(kind, ark.GetRawText()));

        return new RawSegment(QQEventTranslator.Platform, string.IsNullOrWhiteSpace(kind) ? "ark" : kind, ark.Clone());
    }

    public static IEnumerable<RawSegment> FromElements(IReadOnlyList<QQIncomingMessageElement>? elements,
        bool includeQuoted)
    {
        foreach (var element in elements ?? [])
        {
            if (!includeQuoted && element.MessageType == QuoteMessageType) continue;
            if (ToSegment(element.ArkData) is { } segment) yield return segment;
            foreach (var child in FromElements(element.MessageElements, includeQuoted))
                yield return child;
        }
    }
}
