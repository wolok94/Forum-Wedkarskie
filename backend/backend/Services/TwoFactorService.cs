using System.Security.Cryptography;
using backend.Data;
using backend.Entities;
using backend.Entities.Enums;
using backend.Options;
using backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace backend.Services;

public class TwoFactorService(
    ForumDbContext db,
    IEmailSender emailSender,
    IOptions<TwoFactorOptions> options,
    ILogger<TwoFactorService> logger) : ITwoFactorService
{
    // kod ma tylko 6 cyfr i krótki czas życia, a liczbę prób ogranicza MaxAttempts – niższy koszt BCrypta wystarczy
    private const int CodeWorkFactor = 10;

    private const string Expired = "Kod wygasł lub został już użyty. Wyślij nowy kod.";
    private const string TooManyAttempts = "Zbyt wiele nieudanych prób. Wyślij nowy kod.";

    private readonly TwoFactorOptions _opt = options.Value;

    public async Task<TwoFactorIssueResult> IssueCodeAsync(Guid userId, string sendTo, TwoFactorPurpose purpose,
        string identifier, string ipAddress, string? target = null)
    {
        var now = DateTime.UtcNow;

        // cooldown liczony osobno dla każdego celu – zmiana e-maila wysyła dwa kody jeden po drugim
        var lastSentAt = await db.TwoFactorCodes
            .Where(c => c.UserId == userId && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => (DateTime?)c.CreatedAt)
            .FirstOrDefaultAsync();

        if (lastSentAt is not null)
        {
            var wait = (int)Math.Ceiling((lastSentAt.Value.AddSeconds(_opt.ResendCooldownSeconds) - now).TotalSeconds);
            if (wait > 0)
                return new TwoFactorIssueResult(false,
                    Error: $"Kod został wysłany przed chwilą. Odczekaj {wait} s przed wysłaniem kolejnego.",
                    RetryAfterSeconds: wait);
        }

        await InvalidateActiveCodesAsync(userId, purpose);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var entity = new TwoFactorCode
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Purpose = purpose,
            Target = target,
            CodeHash = BCrypt.Net.BCrypt.HashPassword(code, CodeWorkFactor),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(_opt.CodeLifetimeMinutes),
            FailedAttempts = 0
        };
        db.TwoFactorCodes.Add(entity);
        await db.SaveChangesAsync();

        try
        {
            var (subject, action) = Describe(purpose);
            await emailSender.SendAsync(
                sendTo,
                $"Forum Wędkarskie – {subject}",
                $"""
                 Cześć!

                 Kod {action}: {code}

                 Kod jest ważny przez {_opt.CodeLifetimeMinutes} minut. Nikomu go nie podawaj.
                 Jeśli to nie Ty, zignoruj tę wiadomość i zmień hasło do swojego konta.

                 Forum Wędkarskie
                 """);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się wysłać kodu 2FA ({Purpose}) do użytkownika {UserId}", purpose, userId);
            // nieudana wysyłka nie powinna blokować kolejnej próby cooldownem
            db.TwoFactorCodes.Remove(entity);
            await db.SaveChangesAsync();
            return new TwoFactorIssueResult(false, Error: "Nie udało się wysłać kodu weryfikacyjnego. Spróbuj ponownie później.");
        }

        db.AddSecurityEvent(userId, identifier, SecurityEventTypes.TwoFactorCodeSent, ipAddress);
        await db.SaveChangesAsync();
        return new TwoFactorIssueResult(true, entity.Id);
    }

    public async Task<TwoFactorVerifyResult> VerifyChallengeAsync(Guid challengeId, string code, string ipAddress)
    {
        var entity = await db.TwoFactorCodes.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == challengeId && c.Purpose == TwoFactorPurpose.Login);
        return await VerifyAsync(entity, code, ipAddress, consume: true);
    }

    public async Task<TwoFactorVerifyResult> VerifyLatestAsync(Guid userId, TwoFactorPurpose purpose, string code,
        string ipAddress, string? target = null, bool consume = true)
    {
        var entity = await db.TwoFactorCodes.AsNoTracking()
            .Where(c => c.UserId == userId && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync();

        // kod na nowy adres jest ważny tylko dla adresu, na który go wysłano
        if (entity is not null && target is not null &&
            !string.Equals(entity.Target, target, StringComparison.OrdinalIgnoreCase))
            return new TwoFactorVerifyResult(false, Error: Expired);

        return await VerifyAsync(entity, code, ipAddress, consume);
    }

    public async Task<bool> ConsumeAsync(params Guid[] codeIds)
    {
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync();

        foreach (var id in codeIds)
        {
            // warunek UsedAt == null w UPDATE chroni przed dwukrotnym użyciem tego samego kodu
            var marked = await db.TwoFactorCodes
                .Where(c => c.Id == id && c.UsedAt == null && c.ExpiresAt > now && c.FailedAttempts < _opt.MaxAttempts)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now));
            if (marked == 0)
                return false; // transakcja wycofa się przy Dispose
        }

        await tx.CommitAsync();
        return true;
    }

    public async Task<StepUpResult> StepUpAsync(Guid userId, string sendTo, string identifier, TwoFactorPurpose purpose,
        string? code, string ipAddress, string? target = null, bool consume = true)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            var issued = await IssueCodeAsync(userId, sendTo, purpose, identifier, ipAddress, target);
            return issued.Success
                ? new StepUpResult(StepUpStatus.CodeSent, MaskEmail(sendTo))
                : new StepUpResult(StepUpStatus.Failed, Error: issued.Error, RetryAfterSeconds: issued.RetryAfterSeconds);
        }

        var verified = await VerifyLatestAsync(userId, purpose, code, ipAddress, target, consume);
        return verified.Success
            ? new StepUpResult(StepUpStatus.Verified, CodeId: verified.CodeId)
            : new StepUpResult(StepUpStatus.Failed, Error: verified.Error);
    }

    public async Task InvalidateActiveCodesAsync(Guid userId, TwoFactorPurpose? purpose = null)
    {
        var now = DateTime.UtcNow;
        await db.TwoFactorCodes
            .Where(c => c.UserId == userId && c.UsedAt == null && c.ExpiresAt > now &&
                        (purpose == null || c.Purpose == purpose))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedAt, now));
    }

    private async Task<TwoFactorVerifyResult> VerifyAsync(TwoFactorCode? entity, string code, string ipAddress, bool consume)
    {
        var now = DateTime.UtcNow;

        if (entity is null || entity.UsedAt is not null || entity.ExpiresAt <= now)
            return new TwoFactorVerifyResult(false, Error: Expired);

        if (entity.FailedAttempts >= _opt.MaxAttempts)
            return new TwoFactorVerifyResult(false, Error: TooManyAttempts);

        if (!BCrypt.Net.BCrypt.Verify(code.Trim(), entity.CodeHash))
        {
            // atomowo w bazie – równoległe żądania nie zgubią inkrementacji
            await db.TwoFactorCodes
                .Where(c => c.Id == entity.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.FailedAttempts, c => (short)(c.FailedAttempts + 1)));
            db.AddSecurityEvent(entity.UserId, null, SecurityEventTypes.TwoFactorFailed, ipAddress);
            await db.SaveChangesAsync();

            var left = _opt.MaxAttempts - entity.FailedAttempts - 1;
            return new TwoFactorVerifyResult(false, Error: left > 0
                ? $"Nieprawidłowy kod weryfikacyjny. Pozostałe próby: {left}."
                : TooManyAttempts);
        }

        if (consume && !await ConsumeAsync(entity.Id))
            return new TwoFactorVerifyResult(false, Error: Expired);

        db.AddSecurityEvent(entity.UserId, null, SecurityEventTypes.TwoFactorOk, ipAddress);
        await db.SaveChangesAsync();
        return new TwoFactorVerifyResult(true, entity.UserId, entity.Id);
    }

    private static (string Subject, string Action) Describe(TwoFactorPurpose purpose) => purpose switch
    {
        TwoFactorPurpose.Login => ("kod logowania", "do zalogowania"),
        TwoFactorPurpose.EnableTwoFactor => ("włączenie weryfikacji dwuetapowej", "do włączenia weryfikacji dwuetapowej"),
        TwoFactorPurpose.DisableTwoFactor => ("wyłączenie weryfikacji dwuetapowej", "do WYŁĄCZENIA weryfikacji dwuetapowej"),
        TwoFactorPurpose.ChangePassword => ("zmiana hasła", "do zmiany hasła"),
        TwoFactorPurpose.ChangeEmail => ("zmiana adresu e-mail", "do zmiany adresu e-mail Twojego konta"),
        TwoFactorPurpose.ConfirmNewEmail => ("potwierdzenie adresu e-mail", "potwierdzający ten adres jako nowy e-mail konta"),
        _ => ("kod weryfikacyjny", "weryfikacyjny")
    };

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 0) return "***";
        var local = email[..at];
        var visible = local.Length <= 2 ? local[..1] : local[..2];
        return $"{visible}***{email[at..]}";
    }
}
