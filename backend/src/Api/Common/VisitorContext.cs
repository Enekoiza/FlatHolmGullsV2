namespace Api.Common;

using System.Text.RegularExpressions;

public static partial class VisitorContext
{
    public static (string? Ip, bool IsMobile) From(HttpContext http)
    {
        // UseForwardedHeaders (Program.cs) already rewrites RemoteIpAddress from
        // X-Forwarded-For for requests coming through the trusted Caddy proxy.
        var ip = http.Connection.RemoteIpAddress?.ToString();
        var isMobile = MobileUserAgent().IsMatch(http.Request.Headers.UserAgent.ToString());
        return (ip, isMobile);
    }

    // The iOS app sends URLSession's default User-Agent ("<app>/<build> CFNetwork/… Darwin/…"), which names no device; the app only runs on iPhone and iPad.
    [GeneratedRegex("Mobi|Android|iPhone|iPad|iPod|Windows Phone|CFNetwork/", RegexOptions.IgnoreCase)]
    private static partial Regex MobileUserAgent();
}
