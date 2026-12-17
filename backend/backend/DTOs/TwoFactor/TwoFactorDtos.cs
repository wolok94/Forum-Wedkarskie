using System.ComponentModel.DataAnnotations;

namespace backend.DTOs.TwoFactor;

// Odpowiedź /api/auth/login, gdy konto ma włączone 2FA – zamiast tokenu.
public record TwoFactorChallengeResponse(Guid ChallengeId, string MaskedEmail, bool RequiresTwoFactor = true);

public class TwoFactorLoginRequest
{
    [Required]
    public Guid ChallengeId { get; set; }

    [Required(ErrorMessage = "Podaj kod weryfikacyjny.")]
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Kod musi mieć 6 cyfr.")]
    public string Code { get; set; } = string.Empty;
}
