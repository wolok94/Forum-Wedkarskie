using backend.Entities.Enums;

namespace backend.Services.Interfaces;

public record TwoFactorIssueResult(bool Success, Guid ChallengeId = default, string? Error = null, int? RetryAfterSeconds = null);

public record TwoFactorVerifyResult(bool Success, Guid UserId = default, Guid CodeId = default, string? Error = null);

public enum StepUpStatus { CodeSent, Verified, Failed }

// Wynik "potwierdź operację kodem": bez kodu – wysyłamy go; z kodem – sprawdzamy.
public record StepUpResult(StepUpStatus Status, string? MaskedEmail = null, Guid CodeId = default,
    string? Error = null, int? RetryAfterSeconds = null);

public interface ITwoFactorService
{
    // Generuje nowy kod danego celu, unieważnia poprzednie tego samego celu i wysyła go na podany adres.
    Task<TwoFactorIssueResult> IssueCodeAsync(Guid userId, string sendTo, TwoFactorPurpose purpose,
        string identifier, string ipAddress, string? target = null);

    // Logowanie: kod musi należeć do konkretnego challenge'a zwróconego przez /login.
    Task<TwoFactorVerifyResult> VerifyChallengeAsync(Guid challengeId, string code, string ipAddress);

    // Operacje na koncie: sprawdza najnowszy kod danego celu. consume = false pozwala sprawdzić
    // kilka kodów naraz (zmiana e-maila) i zużyć je dopiero, gdy wszystkie są poprawne.
    Task<TwoFactorVerifyResult> VerifyLatestAsync(Guid userId, TwoFactorPurpose purpose, string code,
        string ipAddress, string? target = null, bool consume = true);

    // Zużywa wcześniej sprawdzone kody; false, jeśli któryś został w międzyczasie użyty.
    Task<bool> ConsumeAsync(params Guid[] codeIds);

    // code == null -> wysyła kod (CodeSent); w przeciwnym razie go sprawdza (Verified / Failed).
    Task<StepUpResult> StepUpAsync(Guid userId, string sendTo, string identifier, TwoFactorPurpose purpose,
        string? code, string ipAddress, string? target = null, bool consume = true);

    Task InvalidateActiveCodesAsync(Guid userId, TwoFactorPurpose? purpose = null);
}
