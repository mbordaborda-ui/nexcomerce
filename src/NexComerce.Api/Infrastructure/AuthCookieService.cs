using NexComerce.Infrastructure.Security;

namespace NexComerce.Api.Infrastructure;

/// <summary>
/// Centralizes the HttpOnly refresh cookie and the readable CSRF cookie used for the
/// cookie-based session flow. Access tokens stay in memory on the client.
/// </summary>
public sealed class AuthCookieService(IConfiguration config)
{
    public const string RefreshCookieName = "nex_refresh";
    public const string CsrfCookieName = "nex_csrf";
    public const string CsrfHeaderName = "X-CSRF-Token";

    public void SetSessionCookies(HttpContext http, string refreshToken, DateTime refreshExpiresAt)
    {
        var isHttps = http.Request.IsHttps;
        var sameSite = isHttps ? SameSiteMode.None : SameSiteMode.Lax;
        var secure = isHttps;

        http.Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/api/auth",
            Expires = refreshExpiresAt,
            IsEssential = true
        });

        http.Response.Cookies.Append(CsrfCookieName, SecureToken.Create(), new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = sameSite,
            Path = "/",
            Expires = refreshExpiresAt,
            IsEssential = true
        });
    }

    public void ClearSessionCookies(HttpContext http)
    {
        var isHttps = http.Request.IsHttps;
        var sameSite = isHttps ? SameSiteMode.None : SameSiteMode.Lax;

        http.Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = isHttps,
            SameSite = sameSite,
            Path = "/api/auth"
        });
        http.Response.Cookies.Delete(CsrfCookieName, new CookieOptions
        {
            Secure = isHttps,
            SameSite = sameSite,
            Path = "/"
        });
    }

    public string? ReadRefreshToken(HttpContext http) => http.Request.Cookies[RefreshCookieName];

    /// <summary>
    /// Double-submit CSRF check with an Origin fallback. The readable cookie works when
    /// the SPA and API share an origin; when they are on different domains the browser
    /// cannot expose the API cookie to JS, so a strict Origin allowlist protects the
    /// cookie-authenticated endpoints instead.
    /// </summary>
    public bool ValidateCsrf(HttpContext http)
    {
        var method = http.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) ||
            HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method))
            return true;

        var refresh = http.Request.Cookies[RefreshCookieName];
        if (string.IsNullOrEmpty(refresh)) return true;

        var cookieToken = http.Request.Cookies[CsrfCookieName];
        var headerToken = http.Request.Headers[CsrfHeaderName].ToString();
        if (!string.IsNullOrEmpty(cookieToken) && !string.IsNullOrEmpty(headerToken) &&
            SecureToken.FixedTimeEquals(cookieToken, headerToken))
            return true;

        var origin = http.Request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin) && IsAllowedOrigin(http, origin)) return true;

        // Same-origin fetch without an Origin header is still a browser request.
        var fetchSite = http.Request.Headers["Sec-Fetch-Site"].ToString();
        return string.IsNullOrEmpty(origin) &&
               (fetchSite == "same-origin" || fetchSite == "none");
    }

    private bool IsAllowedOrigin(HttpContext http, string origin)
    {
        var current = $"{http.Request.Scheme}://{http.Request.Host}";
        if (string.Equals(origin.TrimEnd('/'), current.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            return true;

        var allowed = config.GetSection("Cors:Origins").Get<string[]>() ?? [];
        return allowed.Any(item => !string.IsNullOrWhiteSpace(item) &&
            string.Equals(item.TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
    }
}
