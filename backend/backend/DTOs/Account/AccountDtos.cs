using System.ComponentModel.DataAnnotations;
using System.Text;

namespace backend.DTOs.Account;

public record AccountInfoResponse(string Email, bool TwoFactorEnabled);

// Zwracane ze statusem 202, gdy operacja wymaga kodu: kod został wysłany, wyślij żądanie ponownie razem z kodem.
public record CodeRequiredResponse(
    string MaskedEmail,
    string? MaskedCurrentEmail = null,
    bool RequiresCurrentEmailCode = false,
    bool RequiresCode = true);

public class ConfirmCodeRequest
{
    [Required(ErrorMessage = "Podaj kod weryfikacyjny.")]
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Kod musi mieć 6 cyfr.")]
    public string Code { get; set; } = string.Empty;
}

public class DisableTwoFactorRequest
{
    [Required(ErrorMessage = "Hasło jest wymagane.")]
    public string Password { get; set; } = string.Empty;

    // pusty przy pierwszym wywołaniu – wtedy wysyłamy kod
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Kod musi mieć 6 cyfr.")]
    public string? Code { get; set; }
}

public class ChangePasswordRequest : IValidatableObject
{
    [Required(ErrorMessage = "Podaj obecne hasło.")]
    public string CurrentPassword { get; set; } = string.Empty;

    // te same zasady co przy rejestracji (RegisterRequest)
    [Required(ErrorMessage = "Nowe hasło jest wymagane.")]
    [MinLength(8, ErrorMessage = "Hasło musi mieć co najmniej 8 znaków.")]
    [RegularExpression(@"(?=.*\p{L})(?=.*\d).*",
        ErrorMessage = "Hasło musi zawierać co najmniej jedną literę i jedną cyfrę.")]
    public string NewPassword { get; set; } = string.Empty;

    // wymagany tylko przy włączonym 2FA
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Kod musi mieć 6 cyfr.")]
    public string? Code { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Encoding.UTF8.GetByteCount(NewPassword) > 72)
            yield return new ValidationResult("Hasło jest za długie.", [nameof(NewPassword)]);
    }
}

public class ChangeEmailRequest
{
    [Required(ErrorMessage = "Podaj nowy adres e-mail.")]
    [EmailAddress(ErrorMessage = "Nieprawidłowy adres e-mail.")]
    [MaxLength(255, ErrorMessage = "E-mail może mieć maksymalnie 255 znaków.")]
    public string NewEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Hasło jest wymagane.")]
    public string Password { get; set; } = string.Empty;

    // kod wysłany na NOWY adres – zawsze wymagany
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Kod musi mieć 6 cyfr.")]
    public string? NewEmailCode { get; set; }

    // kod wysłany na OBECNY adres – wymagany przy włączonym 2FA
    [RegularExpression(@"^\s*\d{6}\s*$", ErrorMessage = "Kod musi mieć 6 cyfr.")]
    public string? CurrentEmailCode { get; set; }
}
