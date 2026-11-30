namespace backend.Entities;

public class PostRating
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public short Value { get; set; }
    public DateTime CreatedAt { get; set; }
}
