namespace backend.Options;

// Blokada konta po serii nieudanych logowań (raport bezpieczeństwa F-04).
public class LoginProtectionOptions
{
    public const string Section = "LoginProtection";

    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
}
