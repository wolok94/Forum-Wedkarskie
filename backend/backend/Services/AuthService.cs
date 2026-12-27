using backend.Authorization;
using backend.Data;
using backend.DTOs.Auth;
using backend.DTOs.TwoFactor;
using backend.Entities;
using backend.Entities.Enums;
using backend.Options;
using backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Services;

public class AuthService(ForumDbContext db, ISessionService sessions, ITwoFactorService twoFactor,
    IOptions<LoginProtectionOptions> loginProtection) : IAuthService
{
    private readonly LoginProtectionOptions _lockout = loginProtection.Value;

    private const int BcryptWorkFactor = 12;   // tak samo jak hashe w seederze ($2b$12$...)

    // sprawdzamy go, gdy użytkownik nie istnieje – czas odpowiedzi nie zdradza, czy login jest w bazie
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("dummy-password", BcryptWorkFactor);

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, string ipAddress)
    {
        var username = request.Username.Trim();
        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
            return new AuthResult(false, Error: "Konto z tym adresem e-mail już istnieje.");

        if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower()))
            return new AuthResult(false, Error: "Ta nazwa użytkownika jest zajęta.");

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, BcryptWorkFactor),
            RoleId = Role.UserId,           // nowy użytkownik ZAWSZE dostaje rolę user
            CreatedAt = DateTime.UtcNow
        };

        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // dwie rejestracje w tej samej chwili – złapie to unikalny indeks w bazie
            return new AuthResult(false, Error: "Nazwa użytkownika lub e-mail są już zajęte.");
        }

        return new AuthResult(true, await sessions.StartAsync(user.Id, user.Username, AppRoles.User, ipAddress));
    }

    public async Task<AuthResult> LoginAsync(LoginRequest request, string ipAddress)
    {
        var login = request.Login.Trim().ToLowerInvariant();

        var user = await db.Users
            .Where(u => u.DeletedAt == null &&
                        (u.Email.ToLower() == login || u.Username.ToLower() == login))
            .Select(u => new { u.Id, u.Username, u.Email, u.PasswordHash, u.TwoFactorEnabled, RoleName = u.Role.Name })
            .FirstOrDefaultAsync();

        var identifier = login.Length > 255 ? login[..255] : login;

        // Po serii błędnych haseł nie sprawdzamy już hasła wcale, więc zgadywanie nic nie da.
        // Ten sam komunikat dla istniejących i nieistniejących kont – blokada nie zdradza, czy login jest w bazie.
        if (await LockoutSecondsAsync(user?.Id, identifier) is { } wait)
            return new AuthResult(false, Error: "Zbyt wiele nieudanych prób logowania. Spróbuj ponownie później.",
                RetryAfterSeconds: wait);

        var passwordOk = BCrypt.Net.BCrypt.Verify(request.Password, user?.PasswordHash ?? DummyHash);

        if (user is null || !passwordOk)
        {
            db.AddSecurityEvent(user?.Id, identifier, SecurityEventTypes.LoginFailed, ipAddress);
            await db.SaveChangesAsync();
            return new AuthResult(false, Error: "Nieprawidłowy login lub hasło.");   // jeden komunikat dla obu przypadków
        }

        var banError = await db.GetBanMessageAsync(user.Id, DateTime.UtcNow);
        if (banError is not null)
            return new AuthResult(false, Error: banError);

        if (user.TwoFactorEnabled)
        {
            // hasło poprawne, ale token dostanie dopiero po podaniu kodu z maila
            var issued = await twoFactor.IssueCodeAsync(user.Id, user.Email, TwoFactorPurpose.Login, user.Username, ipAddress);
            if (!issued.Success)
                return new AuthResult(false, Error: issued.Error, RetryAfterSeconds: issued.RetryAfterSeconds);

            return new AuthResult(true,
                Challenge: new TwoFactorChallengeResponse(issued.ChallengeId, TwoFactorService.MaskEmail(user.Email)));
        }

        return new AuthResult(true, await sessions.StartAsync(user.Id, user.Username, user.RoleName, ipAddress));
    }

    public async Task<AuthResult> CompleteTwoFactorLoginAsync(TwoFactorLoginRequest request, string ipAddress)
    {
        var verified = await twoFactor.VerifyChallengeAsync(request.ChallengeId, request.Code, ipAddress);
        if (!verified.Success)
            return new AuthResult(false, Error: verified.Error);

        var user = await db.Users
            .Where(u => u.Id == verified.UserId && u.DeletedAt == null && u.TwoFactorEnabled)
            .Select(u => new { u.Id, u.Username, RoleName = u.Role.Name })
            .FirstOrDefaultAsync();

        if (user is null)
            return new AuthResult(false, Error: "Nie udało się zalogować. Spróbuj ponownie.");

        // ban mógł zostać nałożony między wysłaniem kodu a jego wpisaniem
        var banError = await db.GetBanMessageAsync(user.Id, DateTime.UtcNow);
        if (banError is not null)
            return new AuthResult(false, Error: banError);

        return new AuthResult(true, await sessions.StartAsync(user.Id, user.Username, user.RoleName, ipAddress));
    }

    // Ile sekund konto jest jeszcze zablokowane, albo null. Liczą się błędne hasła z ostatnich LockoutMinutes,
    // ale tylko te po ostatnim udanym logowaniu. Dla istniejącego konta liczymy po jego id (nick i e-mail razem),
    // dla nieistniejącego po wpisanym loginie.
    private async Task<int?> LockoutSecondsAsync(Guid? userId, string identifier)
    {
        var now = DateTime.UtcNow;
        var since = now.AddMinutes(-_lockout.LockoutMinutes);
        var events = db.SecurityEvents.AsNoTracking();

        IQueryable<SecurityEvent> failures;
        if (userId is { } id)
        {
            var lastSuccess = await events.Where(e => e.UserId == id && e.EventType == SecurityEventTypes.LoginOk)
                .MaxAsync(e => (DateTime?)e.CreatedAt);
            if (lastSuccess > since) since = lastSuccess.Value;
            failures = events.Where(e => e.UserId == id);
        }
        else
        {
            failures = events.Where(e => e.UserId == null && e.Identifier == identifier);
        }

        var recent = await failures
            .Where(e => e.EventType == SecurityEventTypes.LoginFailed && e.CreatedAt > since)
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => e.CreatedAt)
            .Take(_lockout.MaxFailedAttempts)
            .ToListAsync();

        if (recent.Count < _lockout.MaxFailedAttempts) return null;

        var lockedUntil = recent[^1].AddMinutes(_lockout.LockoutMinutes);
        return Math.Max(1, (int)Math.Ceiling((lockedUntil - now).TotalSeconds));
    }
}
