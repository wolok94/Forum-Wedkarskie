using backend.Data;
using backend.DTOs.Ratings;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

// Zasady ocen i reputacji (ustalone w zespole, karta 1):
//  - 👍 = +1, 👎 = -1; widoczne oba liczniki i wynik netto (może być ujemny),
//  - reputacja = suma wyników netto postów i komentarzy użytkownika (waga 1:1, może być ujemna),
//  - liczą się tylko widoczne treści: usunięty post/komentarz (lub komentarz pod usuniętym postem) nie daje reputacji.
public static class RatingQueries
{
    public static async Task<ReputationResponse> GetReputationAsync(this ForumDbContext db, Guid userId)
    {
        var fromPosts = await db.PostRatings
            .Where(r => r.Post.AuthorId == userId && r.Post.DeletedAt == null)
            .SumAsync(r => (int?)r.Value) ?? 0;

        var fromComments = await db.CommentRatings
            .Where(r => r.Comment.AuthorId == userId &&
                        r.Comment.DeletedAt == null &&
                        r.Comment.Post.DeletedAt == null)
            .SumAsync(r => (int?)r.Value) ?? 0;

        return new ReputationResponse(userId, fromPosts + fromComments, fromPosts, fromComments);
    }

    public static async Task<RatingSummary> GetPostRatingAsync(this ForumDbContext db, Guid postId, Guid? userId)
    {
        var votes = await db.PostRatings.Where(r => r.PostId == postId)
            .Select(r => new { r.UserId, r.Value }).ToListAsync();
        return Summarize(votes.Select(v => (v.UserId, v.Value)), userId);
    }

    public static async Task<RatingSummary> GetCommentRatingAsync(this ForumDbContext db, Guid commentId, Guid? userId)
    {
        var votes = await db.CommentRatings.Where(r => r.CommentId == commentId)
            .Select(r => new { r.UserId, r.Value }).ToListAsync();
        return Summarize(votes.Select(v => (v.UserId, v.Value)), userId);
    }

    private static RatingSummary Summarize(IEnumerable<(Guid UserId, short Value)> votes, Guid? userId)
    {
        var list = votes.ToList();
        var up = list.Count(v => v.Value > 0);
        var down = list.Count(v => v.Value < 0);
        int? mine = userId is null ? null : list.Where(v => v.UserId == userId).Select(v => (int?)v.Value).FirstOrDefault();
        return new RatingSummary(up, down, up - down, mine);
    }
}
