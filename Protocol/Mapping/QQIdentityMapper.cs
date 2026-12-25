using ShiroBot.Model.QQ;
using ShiroBot.SDK.Models;

namespace ShiroBot.Adapter.QQPlatform.Protocol.Mapping;

internal static class QQIdentityMapper
{
    public static MemberRole Role(string? value) => value?.ToLowerInvariant() switch
    {
        "owner" => MemberRole.Owner,
        "admin" => MemberRole.Admin,
        "member" => MemberRole.Member,
        _ => MemberRole.Unknown
    };

    public static MemberRole Role(QGroupRole role) => role switch
    {
        QGroupRole.Owner => MemberRole.Owner,
        QGroupRole.Admin => MemberRole.Admin,
        QGroupRole.Member => MemberRole.Member,
        _ => MemberRole.Unknown
    };

    /// <summary>Upgrades plain HTTP QQ avatar CDN URLs to HTTPS so HTTPS dashboards do not block them as mixed content.</summary>
    public static string? NormalizeAvatarUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return value;
        if (uri.Scheme == Uri.UriSchemeHttp &&
            (uri.Host.EndsWith(".qlogo.cn", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.Equals("qlogo.cn", StringComparison.OrdinalIgnoreCase)))
        {
            return new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.AbsoluteUri;
        }

        return value;
    }
}
