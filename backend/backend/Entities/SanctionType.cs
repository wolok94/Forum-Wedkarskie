using backend.Entities.Enums;

namespace backend.Entities;

public class SanctionType
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public SanctionKind Kind { get; set; }
    public int? DefaultDurationMinutes { get; set; }

    public ICollection<UserSanction> Sanctions { get; set; } = new List<UserSanction>();
}
