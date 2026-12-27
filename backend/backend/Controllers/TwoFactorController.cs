using Microsoft.AspNetCore.RateLimiting;
using backend.Data;
using backend.DTOs.Account;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers;

// Włączanie i wyłączanie weryfikacji dwuetapowej (kod e-mail) przez zalogowanego użytkownika.
[ApiController]
[Route("api/account/2fa")]
[Authorize]
public class TwoFactorController(ForumDbContext db, ITwoFactorService twoFactor, IAccountNotifier notifier)
    : AccountControllerBase(db)
{
    // krok 1: wysyłamy kod na maila – dzięki temu 2FA da się włączyć tylko z działającą skrzynką
    [HttpPost("setup")]
    public async Task<IActionResult> StartSetup()
    {
        var user = await FindCurrentUserAsync();
        if (user is null) return Unauthorized();

        if (user.TwoFactorEnabled)
            return BadRequest(new { error = "Weryfikacja dwuetapowa jest już włączona." });

        var step = await twoFactor.StepUpAsync(user.Id, user.Email, user.Username,
            TwoFactorPurpose.EnableTwoFactor, code: null, ClientIp);
        return StepUpResponse(step)!;
    }

    // krok 2: potwierdzenie kodem
    [HttpPost("setup/confirm")]
    public async Task<IActionResult> ConfirmSetup(ConfirmCodeRequest request)
    {
        var user = await FindCurrentUserAsync();
        if (user is null) return Unauthorized();

        if (user.TwoFactorEnabled)
            return BadRequest(new { error = "Weryfikacja dwuetapowa jest już włączona." });

        var verified = await twoFactor.VerifyLatestAsync(user.Id, TwoFactorPurpose.EnableTwoFactor, request.Code, ClientIp);
        if (!verified.Success)
            return BadRequest(new { error = verified.Error });

        user.TwoFactorEnabled = true;
        Db.AddSecurityEvent(user.Id, user.Username, SecurityEventTypes.TwoFactorEnabled, ClientIp);
        await Db.SaveChangesAsync();
        await notifier.TwoFactorEnabledAsync(user.Email);

        return Ok(Info(user));
    }

    // Wyłączenie wymaga hasła ORAZ kodu z maila: samo hasło + przejęta sesja (np. token skradziony przez XSS)
    // nie wystarczą, żeby trwale zdjąć 2FA z konta.
    // Pierwsze wywołanie bez kodu -> 202 + kod wysłany; drugie z kodem -> wyłączenie.
    [EnableRateLimiting(RateLimitPolicies.PasswordCheck)]
    [HttpPost("disable")]
    public async Task<IActionResult> Disable(DisableTwoFactorRequest request)
    {
        var user = await FindCurrentUserAsync();
        if (user is null) return Unauthorized();

        if (!user.TwoFactorEnabled)
            return BadRequest(new { error = "Weryfikacja dwuetapowa jest już wyłączona." });

        // hasło sprawdzamy zawsze, także przed wysłaniem kodu – bez hasła nie da się spamować mailami
        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return BadRequest(new { error = "Nieprawidłowe hasło." });

        var step = await twoFactor.StepUpAsync(user.Id, user.Email, user.Username,
            TwoFactorPurpose.DisableTwoFactor, request.Code, ClientIp);
        if (StepUpResponse(step) is { } response) return response;

        user.TwoFactorEnabled = false;
        Db.AddSecurityEvent(user.Id, user.Username, SecurityEventTypes.TwoFactorDisabled, ClientIp);
        await Db.SaveChangesAsync();
        await twoFactor.InvalidateActiveCodesAsync(user.Id);
        await notifier.TwoFactorDisabledAsync(user.Email);

        return Ok(Info(user));
    }
}
