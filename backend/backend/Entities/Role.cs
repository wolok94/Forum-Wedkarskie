namespace backend.Entities;

public class Role
{
    public static readonly Guid UserId = Guid.Parse("8f1c2a10-0000-4000-8000-000000000001");
    public static readonly Guid ModeratorId = Guid.Parse("8f1c2a10-0000-4000-8000-000000000002");
    public static readonly Guid AdminId = Guid.Parse("8f1c2a10-0000-4000-8000-000000000003");

    public Guid Id { get; set; }
    public string Name { get; set; } = null!;

    public ICollection<User> Users { get; set; } = new List<User>();
}
