namespace backend.Entities;

public class TwoFactorCode
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string CodeHash { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public short FailedAttempts { get; set; }
    public DateTime? UsedAt { get; set; }
}
