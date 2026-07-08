namespace Api.Common;

using System.Text.RegularExpressions;

public static partial class VisitorContext
{
    public static (string? Ip, bool IsMobile) From(HttpContext http)
    {
        var forwarded = http.Request.Headers["X-Forwarded-For"].ToString();
        var ip = !string.IsNullOrWhiteSpace(forwarded)
            ? forwarded.Split(',')[0].Trim()
            : http.Connection.RemoteIpAddress?.ToString();

        var isMobile = MobileUserAgent().IsMatch(http.Request.Headers.UserAgent.ToString());
        return (ip, isMobile);
    }

    [GeneratedRegex("Mobi|Android|iPhone|iPad|iPod|Windows Phone", RegexOptions.IgnoreCase)]
    private static partial Regex MobileUserAgent();
}
