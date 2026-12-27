using Microsoft.AspNetCore.RateLimiting;
using backend.Data;
using backend.DTOs.Account;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

// Dane logowania zalogowanego użytkownika: e-mail, hasło, stan 2FA.
// Zmiany wymagają obecnego hasła, a przy włączonym 2FA także kodu z maila.
[ApiController]
[Route("api/account")]
[Authorize]
public class AccountController(
    ForumDbContext db, ITwoFactorService twoFactor, IAccountNotifier notifier, ISessionService sessions)
    : AccountControllerBase(db)
{
    private const int BcryptWorkFactor = 12;   // tak samo jak w AuthService

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var user = await FindCurrentUserAsync();
        return user is null ? Unauthorized() : Ok(Info(user));
    }

    // Bez 2FA: jedno wywołanie. Z 2FA: pierwsze bez kodu -> 202 + kod wysłany, drugie z kodem -> zmiana.
    [EnableRateLimiting(RateLimitPolicies.PasswordCheck)]
    [HttpPost("password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await FindCurrentUserAsync();
        if (user is null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            return BadRequest(new { error = "Obecne hasło jest nieprawidłowe." });

        if (request.NewPassword == request.CurrentPassword)
            return BadRequest(new { error = "Nowe hasło musi różnić się od obecnego." });

        if (user.TwoFactorEnabled)
        {
            var step = await twoFactor.StepUpAsync(user.Id, user.Email, user.Username,
                TwoFactorPurpose.ChangePassword, request.Code, ClientIp);
            if (StepUpResponse(step) is { } response) return response;
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword, BcryptWorkFactor);
        Db.AddSecurityEvent(user.Id, user.Username, SecurityEventTypes.PasswordChanged, ClientIp);
        await Db.SaveChangesAsync();

        // stare hasło mogło wyciec – wylogowujemy wszystkie inne urządzenia, bieżąca sesja zostaje
        await sessions.RevokeAllAsync(user.Id, exceptJti: CurrentJti);
        await notifier.PasswordChangedAsync(user.Email);

        return Ok(new { message = "Hasło zostało zmienione. Wylogowano pozostałe urządzenia." });
    }

    // Zawsze wymaga kodu wysłanego na NOWY adres (literówka odcięłaby konto od maili i 2FA),
    // a przy włączonym 2FA dodatkowo kodu z OBECNEGO adresu – inaczej podmiana maila omijałaby 2FA.
    [EnableRateLimiting(RateLimitPolicies.PasswordCheck)]
    [HttpPost("email")]
    public async Task<IActionResult> ChangeEmail(ChangeEmailRequest request)
    {
        var user = await FindCurrentUserAsync();
        if (user is null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return BadRequest(new { error = "Nieprawidłowe hasło." });

        var newEmail = request.NewEmail.Trim().ToLowerInvariant();
        if (newEmail == user.Email.ToLowerInvariant())
            return BadRequest(new { error = "To jest Twój obecny adres e-mail." });

        if (await Db.Users.AnyAsync(u => u.Id != user.Id && u.Email.ToLower() == newEmail))
            return Conflict(new { error = "Konto z tym adresem e-mail już istnieje." });

        var codesMissing = string.IsNullOrWhiteSpace(request.NewEmailCode) ||
                           (user.TwoFactorEnabled && string.IsNullOrWhiteSpace(request.CurrentEmailCode));

        if (codesMissing)
        {
            // pierwsze wywołanie (lub "wyślij ponownie"): wysyłamy wszystkie potrzebne kody
            var toNew = await twoFactor.StepUpAsync(user.Id, newEmail, user.Username,
                TwoFactorPurpose.ConfirmNewEmail, code: null, ClientIp, target: newEmail);
            if (toNew.Status == StepUpStatus.Failed)
                return FailureResponse(toNew.Error, toNew.RetryAfterSeconds);

            string? maskedCurrent = null;
            if (user.TwoFactorEnabled)
            {
                var toCurrent = await twoFactor.StepUpAsync(user.Id, user.Email, user.Username,
                    TwoFactorPurpose.ChangeEmail, code: null, ClientIp);
                if (toCurrent.Status == StepUpStatus.Failed)
                    return FailureResponse(toCurrent.Error, toCurrent.RetryAfterSeconds);
                maskedCurrent = toCurrent.MaskedEmail;
            }

            return Accepted(new CodeRequiredResponse(toNew.MaskedEmail!, maskedCurrent, user.TwoFactorEnabled));
        }

        // sprawdzamy wszystkie kody bez zużywania, a zużywamy je razem dopiero, gdy każdy jest poprawny –
        // pomyłka w jednym nie "spala" drugiego
        var codeIds = new List<Guid>();

        if (user.TwoFactorEnabled)
        {
            var current = await twoFactor.VerifyLatestAsync(user.Id, TwoFactorPurpose.ChangeEmail,
                request.CurrentEmailCode!, ClientIp, consume: false);
            if (!current.Success)
                return BadRequest(new { error = $"Kod z obecnego adresu: {current.Error}" });
            codeIds.Add(current.CodeId);
        }

        var confirmed = await twoFactor.VerifyLatestAsync(user.Id, TwoFactorPurpose.ConfirmNewEmail,
            request.NewEmailCode!, ClientIp, target: newEmail, consume: false);
        if (!confirmed.Success)
            return BadRequest(new { error = $"Kod z nowego adresu: {confirmed.Error}" });
        codeIds.Add(confirmed.CodeId);

        if (!await twoFactor.ConsumeAsync([.. codeIds]))
            return BadRequest(new { error = "Kod wygasł lub został już użyty. Wyślij nowy kod." });

        var oldEmail = user.Email;
        user.Email = newEmail;
        Db.AddSecurityEvent(user.Id, user.Username, SecurityEventTypes.EmailChanged, ClientIp);

        try
        {
            await Db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // ktoś zajął ten adres w międzyczasie – złapie to unikalny indeks
            return Conflict(new { error = "Konto z tym adresem e-mail już istnieje." });
        }

        await twoFactor.InvalidateActiveCodesAsync(user.Id);
        await notifier.EmailChangedAsync(oldEmail, newEmail);

        return Ok(Info(user));
    }
}
