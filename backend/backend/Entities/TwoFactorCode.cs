using backend.Entities.Enums;

namespace backend.Entities;

public class TwoFactorCode
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    // do czego służy kod – kod wysłany np. do logowania nie zadziała przy wyłączaniu 2FA
    public TwoFactorPurpose Purpose { get; set; }

    // dla zmiany e-maila: nowy adres, na który wysłano kod
    public string? Target { get; set; }

    public string CodeHash { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public short FailedAttempts { get; set; }
    public DateTime? UsedAt { get; set; }
}
