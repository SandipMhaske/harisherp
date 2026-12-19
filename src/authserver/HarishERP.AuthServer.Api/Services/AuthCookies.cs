using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace HarishERP.AuthServer.Services;

/// <summary>
/// Browser sessions keep tokens out of JavaScript: the access and refresh tokens are
/// HttpOnly cookies, and only non-secret display claims are exposed in harish_user.
/// </summary>
public static class AuthCookies
{
    public const string AccessToken = "harish_at";
    public const string RefreshToken = "harish_rt";
    public const string User = "harish_user";

    public static int RefreshTokenDays(IConfiguration config) =>
        int.TryParse(config["Jwt:RefreshTokenDays"], out var days) && days > 0 ? days : 7;

    public static DateTimeOffset AccessTokenExpiry(string accessToken) =>
        ReadExpiry(accessToken) ?? DateTimeOffset.UtcNow.AddMinutes(60);

    public static void SetLegacySession(HttpResponse response, bool secure, string accessToken, string refreshToken, int refreshTokenDays)
    {
        var accessExpiry = AccessTokenExpiry(accessToken);
        SetAccessAndUser(response, secure, accessToken, accessExpiry, DateTimeOffset.UtcNow.AddDays(refreshTokenDays));

        response.Cookies.Append(RefreshToken, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(refreshTokenDays),
            IsEssential = true
        });
    }

    /// <summary>
    /// SSO sessions have no refresh token; the MVC session cookie is what allows re-authorization.
    /// </summary>
    public static void SetSsoSession(HttpResponse response, bool secure, string accessToken)
    {
        var accessExpiry = AccessTokenExpiry(accessToken);
        SetAccessAndUser(response, secure, accessToken, accessExpiry, accessExpiry);
        // A stale password-login refresh cookie must not silently renew a different SSO session.
        Expire(response, RefreshToken, secure, httpOnly: true, path: "/api/auth");
        Expire(response, RefreshToken, secure, httpOnly: true, path: "/auth-api/api/auth");
    }

    public static void ClearSession(HttpResponse response, bool secure)
    {
        Expire(response, AccessToken, secure, httpOnly: true, path: "/");
        Expire(response, User, secure, httpOnly: false, path: "/");
        // No explicit Path: matches the directory-scoped cookie created by login/refresh.
        Expire(response, RefreshToken, secure, httpOnly: true, path: null);
    }

    private static void SetAccessAndUser(HttpResponse response, bool secure, string accessToken, DateTimeOffset accessExpiry, DateTimeOffset userExpiry)
    {
        response.Cookies.Append(AccessToken, accessToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = accessExpiry,
            IsEssential = true
        });

        response.Cookies.Append(User, BuildUserClaims(accessToken), new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = userExpiry,
            IsEssential = true
        });
    }

    private static void Expire(HttpResponse response, string name, bool secure, bool httpOnly, string? path)
    {
        var options = new CookieOptions
        {
            HttpOnly = httpOnly,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UnixEpoch,
            IsEssential = true
        };
        if (path is not null) options.Path = path;
        response.Cookies.Append(name, "", options);
    }

    private static string BuildUserClaims(string accessToken)
    {
        var payload = ReadJwtPayload(accessToken);

        string Claim(string name)
        {
            if (!payload.TryGetProperty(name, out var value)) return "";
            if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in value.EnumerateArray())
                {
                    var text = item.ValueKind == JsonValueKind.String ? item.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(text)) return text;
                }
                return "";
            }
            return value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        }

        static string FirstNonEmpty(params string[] values) =>
            values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v)) ?? "";

        var claims = new
        {
            userName = FirstNonEmpty(Claim("full_name"), Claim("name"), Claim("unique_name"), Claim("preferred_username")),
            role = FirstNonEmpty(Claim("role"), Claim("roles"), Claim("http://schemas.microsoft.com/ws/2008/06/identity/claims/role")),
            tenantKey = Claim("tenant_id"),
            branchKey = Claim("branch_id")
        };
        var json = JsonSerializer.SerializeToUtf8Bytes(claims);
        return Convert.ToBase64String(json).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static DateTimeOffset? ReadExpiry(string token)
    {
        var payload = ReadJwtPayload(token);
        if (!payload.TryGetProperty("exp", out var exp) || !exp.TryGetInt64(out var seconds))
            return null;
        try { return DateTimeOffset.FromUnixTimeSeconds(seconds); }
        catch { return null; }
    }

    private static JsonElement ReadJwtPayload(string token)
    {
        try
        {
            var parts = token.Split('.');
            if (parts.Length < 2) return Empty();
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
            return document.RootElement.Clone();
        }
        catch
        {
            return Empty();
        }
    }

    private static JsonElement Empty()
    {
        using var document = JsonDocument.Parse("{}");
        return document.RootElement.Clone();
    }
}
