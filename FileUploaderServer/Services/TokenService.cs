using FileUploaderServer.Application.Contracts;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FileUploaderServer.Configuration;
using FileUploaderServer.Models;
using Microsoft.IdentityModel.Tokens;

namespace FileUploaderServer.Services;

public sealed class TokenService(JwtSettings settings, TimeProvider timeProvider) : ITokenService
{
    public const string SessionCookieName = "fileuploader_session";
    private static readonly TimeSpan AccessLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);

    public static TokenValidationParameters CreateValidationParameters(JwtSettings settings) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = settings.Issuer,
        ValidateAudience = true,
        ValidAudience = settings.Audience,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = CreateSigningKey(settings),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        NameClaimType = "name",
        RoleClaimType = "role",
        ClockSkew = TimeSpan.FromSeconds(15)
    };

    public IssuedSession StartSession(UserModel user)
    {
        var expiry = timeProvider.GetUtcNow().Add(SessionLifetime);
        var sessionId = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(16));

        return IssueSession(user, expiry, sessionId);
    }

    public IssuedSession RefreshSession(UserModel user) =>
        IssueSession(user, new DateTimeOffset(
            DateTime.SpecifyKind(user.RefreshTokenExpiryTime!.Value, DateTimeKind.Utc)), GetSessionId(user)!);

    public bool IsActive(UserModel user, string token)
    {
        if (GetSessionId(user) is not { } id || user.RefreshTokenExpiryTime is not { } expiry
            || expiry <= timeProvider.GetUtcNow().UtcDateTime)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(user.RefreshToken!), Encoding.ASCII.GetBytes(id + ":" + HashToken(token)));
    }

    public bool IsAccessSessionActive(UserModel user, string? sessionId) =>
        sessionId is not null && sessionId == GetSessionId(user)
        && user.RefreshTokenExpiryTime > timeProvider.GetUtcNow().UtcDateTime;

    private static string? GetSessionId(UserModel user) =>
        user.RefreshToken is { Length: 87 } value && value[22] == ':' ? value[..22] : null;

    public static bool TryReadSessionCookie(HttpRequest request, out long userId, out string token)
    {
        userId = 0;
        token = "";

        if (!request.Cookies.TryGetValue(SessionCookieName, out var cookie))
            return false;

        var separator = cookie.IndexOf('.');

        if (separator < 1 || cookie.Length - separator - 1 != 43 || !long.TryParse(cookie[..separator], out userId))
            return false;

        token = cookie[(separator + 1)..];

        return userId > 0;
    }

    public static void WriteSessionCookie(HttpResponse response, bool secure, IssuedSession session)
    {
        response.Cookies.Append(SessionCookieName,
            FormattableString.Invariant($"{session.Response.Id}.{session.RefreshToken}"),
            CookieOptions(secure, session.ExpiresAt));
        response.Headers.CacheControl = "no-store";
    }

    public static void ClearSessionCookie(HttpResponse response, bool secure) =>
        response.Cookies.Delete(SessionCookieName, CookieOptions(secure));

    public static Claim[] GetClaims(UserModel user) =>
        [new("sub", user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
         new("name", user.UserName),
         new("role", AccountRoles.Normalize(user.Roles))];

    private IssuedSession IssueSession(UserModel user, DateTimeOffset sessionExpiry, string sessionId)
    {
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        user.RefreshToken = sessionId + ":" + HashToken(token);
        user.RefreshTokenExpiryTime = sessionExpiry.UtcDateTime;

        var now = timeProvider.GetUtcNow();
        var accessExpiry = now.Add(AccessLifetime) < sessionExpiry ? now.Add(AccessLifetime) : sessionExpiry;
        var credentials = new SigningCredentials(CreateSigningKey(settings), SecurityAlgorithms.HmacSha256);
        var jwtClaims = GetClaims(user).Append(new Claim("sid", sessionId));
        var jwt = new JwtSecurityToken(settings.Issuer, settings.Audience, jwtClaims,
            now.UtcDateTime, accessExpiry.UtcDateTime, credentials);

        var response = new SessionResponse(new JwtSecurityTokenHandler().WriteToken(jwt), accessExpiry,
            user.Id, user.UserName, AccountRoles.Normalize(user.Roles));

        return new IssuedSession(response, token, sessionExpiry);
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token)));

    private static SymmetricSecurityKey CreateSigningKey(JwtSettings settings) =>
        new(Encoding.UTF8.GetBytes(settings.SigningKey));

    private static CookieOptions CookieOptions(bool secure, DateTimeOffset? expiry = null) => new()
    {
        HttpOnly = true,
        Secure = secure,
        SameSite = SameSiteMode.Strict,
        Path = "/api/Token",
        Expires = expiry
    };
}
