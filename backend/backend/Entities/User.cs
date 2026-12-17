namespace backend.Entities;

public class User
{
    public Guid Id { get; set; }
    public string Username { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;

    public Guid RoleId { get; set; }
    public Role Role { get; set; } = null!;

    public string? AvatarFilename { get; set; }
    public string? Bio { get; set; }

    public bool TwoFactorEnabled { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }

    public ICollection<Post> Posts { get; set; } = new List<Post>();
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public ICollection<UserSanction> SanctionsReceived { get; set; } = new List<UserSanction>();
    public ICollection<UserSanction> SanctionsIssued { get; set; } = new List<UserSanction>();
    public ICollection<UserSession> Sessions { get; set; } = new List<UserSession>();
    public ICollection<TwoFactorCode> TwoFactorCodes { get; set; } = new List<TwoFactorCode>();
    
}
