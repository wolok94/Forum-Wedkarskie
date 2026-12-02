namespace backend.Entities;

public class SecurityEvent
{
    public Guid Id { get; set; }

    public Guid? UserId { get; set; }
    public User? User { get; set; }

    public string? Identifier { get; set; }
    public string EventType { get; set; } = null!;
    public string IpAddress { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
}
