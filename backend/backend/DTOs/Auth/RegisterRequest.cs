    using System.ComponentModel.DataAnnotations;
    using System.Text;

    namespace backend.DTOs.Auth;

    public class RegisterRequest : IValidatableObject
    {
        // Wspólne z edycją profilu (ProfileController). Bez @ i kropek nick nie może udawać adresu e-mail,
        // a logowanie przyjmuje nick albo e-mail.
        public const string UsernamePattern = "^[A-Za-z0-9_]{3,30}$";
        public const string UsernameError = "Nazwa użytkownika musi mieć 3–30 znaków i może zawierać tylko litery, cyfry i _.";

        [Required(ErrorMessage = "Nazwa użytkownika jest wymagana.")]
        [RegularExpression(UsernamePattern, ErrorMessage = UsernameError)]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "E-mail jest wymagany.")]
        [EmailAddress(ErrorMessage = "Nieprawidłowy adres e-mail.")]
        [MaxLength(255, ErrorMessage = "E-mail może mieć maksymalnie 255 znaków.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Hasło jest wymagane.")]
        [MinLength(8, ErrorMessage = "Hasło musi mieć co najmniej 8 znaków.")]
        [RegularExpression(@"(?=.*\p{L})(?=.*\d).*",
            ErrorMessage = "Hasło musi zawierać co najmniej jedną literę i jedną cyfrę.")]
        public string Password { get; set; } = string.Empty;

        // BCrypt bierze pod uwagę tylko pierwsze 72 bajty hasła – dłuższe odrzucamy, zamiast po cichu ucinać
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Encoding.UTF8.GetByteCount(Password) > 72)
                yield return new ValidationResult("Hasło jest za długie.", [nameof(Password)]);
        }
    }

