namespace backend.Entities;

public class CommentRating
{
    public Guid CommentId { get; set; }
    public Comment Comment { get; set; } = null!;

    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public short Value { get; set; }
    public DateTime CreatedAt { get; set; }
}
