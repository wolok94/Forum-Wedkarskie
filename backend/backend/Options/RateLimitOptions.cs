namespace backend.Options;

// Limity żądań na adres IP albo na użytkownika (raport bezpieczeństwa F-02 i F-04).
public class RateLimitOptions
{
    public const string Section = "RateLimits";

    // logowanie, kod 2FA i rejestracja – na adres IP, na minutę
    public int AuthPerMinute { get; set; } = 10;

    // zmiana hasła, e-maila i wyłączenie 2FA, czyli endpointy sprawdzające obecne hasło – na użytkownika, na 15 minut
    public int PasswordChecksPer15Minutes { get; set; } = 10;

    // nowe posty i komentarze – na użytkownika, na minutę
    public int WritesPerMinute { get; set; } = 10;
}
