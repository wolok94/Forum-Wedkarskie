namespace backend.Options;

// Blokada logowania z adresu IP po serii błędnych haseł (raport bezpieczeństwa F-04).
// Uwaga: na localhost wszyscy mają ten sam adres, więc blokada obejmuje wtedy wszystkich.
public class LoginProtectionOptions
{
    public const string Section = "LoginProtection";

    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
}
