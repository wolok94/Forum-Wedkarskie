using System.Security.Cryptography;
using System.Text;
using backend.Data;
using backend.DTOs.Auth;
using backend.Entities;
using backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

// Sesje logowania (tabela UserSessions):
//  - access token (JWT) żyje krótko (Jwt:ExpiresMinutes) i zawiera jti sesji,
//  - refresh token żyje dłużej (Jwt:RefreshTokenDays, liczone od ostatniego użycia), trafia do ciasteczka HttpOnly,
//    a w bazie trzymamy tylko jego hash; przy każdym odświeżeniu jest wymieniany na nowy (rotacja),
//  - użycie starego, już wymienionego refresh tokenu = ktoś go wykradł -> sesja zostaje zakończona.
public class SessionService(ForumDbContext db, ITokenService tokens, IConfiguration config) : ISessionService
{
    private const string SessionExpired = "Sesja wygasła. Zaloguj się ponownie.";

    private int RefreshTokenDays => config.GetValue("Jwt:RefreshTokenDays", 7);

    public async Task<SessionTokens> StartAsync(Guid userId, string username, string role, string ipAddress)
    {
        var now = DateTime.UtcNow;
        var secret = NewSecret();
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            Jti = Guid.NewGuid().ToString("N"),
            UserId = userId,
            RefreshTokenHash = Hash(secret),
            IssuedAt = now,
            ExpiresAt = now.AddDays(RefreshTokenDays)
        };

        db.UserSessions.Add(session);
        db.AddSecurityEvent(userId, username, SecurityEventTypes.LoginOk, ipAddress);
        await db.SaveChangesAsync();

        return Issue(session, secret, userId, username, role);
    }

    public async Task<RefreshResult> RefreshAsync(string refreshToken, string ipAddress)
    {
        if (!TryParse(refreshToken, out var sessionId, out var secret))
            return new RefreshResult(false, Error: SessionExpired);

        var now = DateTime.UtcNow;
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId);

        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now)
            return new RefreshResult(false, Error: SessionExpired);

        var presentedHash = Hash(secret);
        if (!FixedTimeEquals(presentedHash, session.RefreshTokenHash))
        {
            // poprawny identyfikator sesji, ale stary sekret – token został już wymieniony, więc ktoś używa kopii
            session.RevokedAt = now;
            db.AddSecurityEvent(session.UserId, null, SecurityEventTypes.TokenReuseDetected, ipAddress);
            await db.SaveChangesAsync();
            return new RefreshResult(false, Error: SessionExpired);
        }

        var user = await db.Users
            .Where(u => u.Id == session.UserId && u.DeletedAt == null)
            .Select(u => new { u.Id, u.Username, RoleName = u.Role.Name })
            .FirstOrDefaultAsync();

        var banError = user is null ? SessionExpired : await db.GetBanMessageAsync(user.Id, now);
        if (user is null || banError is not null)
        {
            session.RevokedAt = now;
            await db.SaveChangesAsync();
            return new RefreshResult(false, Error: banError);
        }

        // rotacja: warunek na stary hash sprawia, że z dwóch równoczesnych odświeżeń wygrywa tylko jedno
        var newSecret = NewSecret();
        var newExpiresAt = now.AddDays(RefreshTokenDays);
        var rotated = await db.UserSessions
            .Where(s => s.Id == session.Id && s.RefreshTokenHash == session.RefreshTokenHash && s.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.RefreshTokenHash, Hash(newSecret))
                .SetProperty(x => x.ExpiresAt, newExpiresAt));

        if (rotated == 0)
            return new RefreshResult(false, Error: "Sesja została odświeżona w innej karcie. Spróbuj ponownie.", ClearCookie: false);

        db.AddSecurityEvent(user.Id, user.Username, SecurityEventTypes.TokenRefreshed, ipAddress);
        await db.SaveChangesAsync();

        session.ExpiresAt = newExpiresAt;
        return new RefreshResult(true, Issue(session, newSecret, user.Id, user.Username, user.RoleName));
    }

    public async Task EndAsync(string? refreshToken, string? jti, string ipAddress)
    {
        UserSession? session = null;

        if (refreshToken is not null && TryParse(refreshToken, out var sessionId, out var secret))
        {
            var candidate = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId);
            if (candidate is not null && FixedTimeEquals(Hash(secret), candidate.RefreshTokenHash))
                session = candidate;
        }

        if (session is null && jti is not null)
            session = await db.UserSessions.FirstOrDefaultAsync(s => s.Jti == jti);

        if (session is null || session.RevokedAt is not null)
            return;

        session.RevokedAt = DateTime.UtcNow;
        db.AddSecurityEvent(session.UserId, null, SecurityEventTypes.Logout, ipAddress);
        await db.SaveChangesAsync();
    }

    public async Task RevokeAllAsync(Guid userId, string? exceptJti = null)
    {
        var now = DateTime.UtcNow;
        await db.UserSessions
            .Where(s => s.UserId == userId && s.RevokedAt == null && (exceptJti == null || s.Jti != exceptJti))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));
    }

    public Task<bool> IsActiveAsync(string jti, Guid userId, string role)
    {
        var now = DateTime.UtcNow;
        return db.UserSessions.AsNoTracking()
            .AnyAsync(s => s.Jti == jti && s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now
                           && s.User.DeletedAt == null && s.User.Role.Name == role);
    }

    private SessionTokens Issue(UserSession session, string secret, Guid userId, string username, string role)
    {
        var (accessToken, expiresAt) = tokens.CreateToken(userId, username, role, session.Jti);
        return new SessionTokens(
            new AuthResponse(accessToken, expiresAt, userId, username, role),
            $"{session.Id:N}.{secret}",
            session.ExpiresAt);
    }

    // refresh token = "<id sesji>.<losowy sekret>": id pozwala znaleźć sesję, sekret ją potwierdza
    private static bool TryParse(string token, out Guid sessionId, out string secret)
    {
        sessionId = Guid.Empty;
        secret = string.Empty;

        var dot = token.IndexOf('.');
        if (dot <= 0 || dot == token.Length - 1 || !Guid.TryParseExact(token[..dot], "N", out sessionId))
            return false;

        secret = token[(dot + 1)..];
        return true;
    }

    private static string NewSecret() => Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    // sekret ma 256 bitów losowości – zwykły SHA-256 wystarczy (BCrypt jest potrzebny dla haseł, nie dla losowych tokenów)
    private static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    private static bool FixedTimeEquals(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
