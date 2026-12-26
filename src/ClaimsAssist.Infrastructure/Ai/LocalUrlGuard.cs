using System.Net;
using System.Net.Sockets;

namespace ClaimsAssist.Infrastructure.Ai;

/// <summary>
/// "Local" is derived from the URL's host, never declared (D-26): loopback, localhost, the Docker host names,
/// or a private / link-local IP. No DNS lookup, so a public name can't pass by resolving to 127.0.0.1.
/// </summary>
public static class LocalUrlGuard
{
    private static readonly HashSet<string> LocalNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost", "host.docker.internal", "host.containers.internal",
    };

    public static bool IsLocal(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && IsLocal(uri);

    public static bool IsLocal(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var host = uri.IdnHost.TrimEnd('.');
        if (host.Length == 0)
        {
            return false;
        }
        if (LocalNames.Contains(host) || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (!IPAddress.TryParse(host.Trim('[', ']'), out var ip))
        {
            return false;
        }
        if (ip.IsIPv4MappedToIPv6)
        {
            ip = ip.MapToIPv4();
        }
        if (IPAddress.IsLoopback(ip))
        {
            return true;
        }
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = ip.GetAddressBytes();
            return ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || (b[0] & 0xFE) == 0xFC;   // fe80::/10, fec0::/10, fc00::/7
        }
        var v4 = ip.GetAddressBytes();
        return v4[0] == 10
            || (v4[0] == 172 && v4[1] is >= 16 and <= 31)
            || (v4[0] == 192 && v4[1] == 168)
            || (v4[0] == 169 && v4[1] == 254);
    }
}
