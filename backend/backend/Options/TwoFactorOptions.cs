namespace backend.Options;

public class TwoFactorOptions
{
    public const string Section = "TwoFactor";

    public int CodeLifetimeMinutes { get; set; } = 10;
    public int MaxAttempts { get; set; } = 5;
    public int ResendCooldownSeconds { get; set; } = 60;
}
