namespace backend.Entities;

public class UserSanction
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public Guid IssuedById { get; set; }
    public User IssuedBy { get; set; } = null!;

    public Guid SanctionTypeId { get; set; }
    public SanctionType SanctionType { get; set; } = null!;

    public string Reason { get; set; } = null!;
    public DateTime StartsAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public Guid? RevokedById { get; set; }
    public User? RevokedBy { get; set; }
}
