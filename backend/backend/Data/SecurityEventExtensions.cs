using backend.Entities;

namespace backend.Data;

public static class SecurityEventExtensions
{
    // dodaje wpis do SecurityEvents – zapis razem z resztą zmian przy SaveChangesAsync
    public static void AddSecurityEvent(this ForumDbContext db, Guid? userId, string? identifier, string eventType, string ipAddress) =>
        db.SecurityEvents.Add(new SecurityEvent
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Identifier = identifier,
            EventType = eventType,
            IpAddress = ipAddress.Length > 45 ? ipAddress[..45] : ipAddress,
            CreatedAt = DateTime.UtcNow
        });
}
