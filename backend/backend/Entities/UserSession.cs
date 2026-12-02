namespace backend.Entities;

public class UserSession
{
    public Guid Id { get; set; }
    public string Jti { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string RefreshTokenHash { get; set; } = null!;
    public DateTime IssuedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}
