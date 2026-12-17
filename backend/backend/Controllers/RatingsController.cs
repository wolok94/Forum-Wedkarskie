using System.Security.Claims;
using backend.Data;
using backend.DTOs.Ratings;
using backend.Entities;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

// Głosowanie 👍/👎 na posty i komentarze oraz reputacja użytkowników.
// PUT ustawia lub zmienia głos, DELETE go wycofuje; oba zwracają aktualny stan ocen.
[ApiController]
[Route("api")]
[Authorize]
public class RatingsController(ForumDbContext db) : ControllerBase
{
    // ========== POSTY ==========

    [HttpPut("posts/{postId:guid}/vote")]
    public async Task<IActionResult> VotePost(Guid postId, VoteRequest request)
    {
        if (request.Value is not (1 or -1))
            return BadRequest(new { error = "Głos musi mieć wartość 1 albo -1." });

        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var post = await db.Posts.AsNoTracking()
            .Where(p => p.Id == postId && p.DeletedAt == null)
            .Select(p => new { p.AuthorId })
            .FirstOrDefaultAsync();
        if (post is null)
            return NotFound(new { error = "Nie znaleziono posta." });

        if (await CheckCanVoteAsync(userId.Value, post.AuthorId, "postów") is { } denied)
            return denied;

        var vote = await db.PostRatings.FirstOrDefaultAsync(r => r.PostId == postId && r.UserId == userId);
        if (vote is null)
            db.PostRatings.Add(new PostRating
            {
                PostId = postId, UserId = userId.Value, Value = request.Value, CreatedAt = DateTime.UtcNow
            });
        else
            vote.Value = request.Value;

        if (!await TrySaveAsync())
            return Conflict(new { error = "Głos został właśnie zmieniony w innej karcie. Odśwież stronę." });

        return Ok(await db.GetPostRatingAsync(postId, userId));
    }

    [HttpDelete("posts/{postId:guid}/vote")]
    public async Task<IActionResult> UnvotePost(Guid postId)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        await db.PostRatings.Where(r => r.PostId == postId && r.UserId == userId).ExecuteDeleteAsync();
        return Ok(await db.GetPostRatingAsync(postId, userId));
    }

    // ========== KOMENTARZE ==========

    [HttpPut("comments/{commentId:guid}/vote")]
    public async Task<IActionResult> VoteComment(Guid commentId, VoteRequest request)
    {
        if (request.Value is not (1 or -1))
            return BadRequest(new { error = "Głos musi mieć wartość 1 albo -1." });

        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        var comment = await db.Comments.AsNoTracking()
            .Where(c => c.Id == commentId && c.DeletedAt == null && c.Post.DeletedAt == null)
            .Select(c => new { c.AuthorId })
            .FirstOrDefaultAsync();
        if (comment is null)
            return NotFound(new { error = "Nie znaleziono komentarza." });

        if (await CheckCanVoteAsync(userId.Value, comment.AuthorId, "komentarzy") is { } denied)
            return denied;

        var vote = await db.CommentRatings.FirstOrDefaultAsync(r => r.CommentId == commentId && r.UserId == userId);
        if (vote is null)
            db.CommentRatings.Add(new CommentRating
            {
                CommentId = commentId, UserId = userId.Value, Value = request.Value, CreatedAt = DateTime.UtcNow
            });
        else
            vote.Value = request.Value;

        if (!await TrySaveAsync())
            return Conflict(new { error = "Głos został właśnie zmieniony w innej karcie. Odśwież stronę." });

        return Ok(await db.GetCommentRatingAsync(commentId, userId));
    }

    [HttpDelete("comments/{commentId:guid}/vote")]
    public async Task<IActionResult> UnvoteComment(Guid commentId)
    {
        var userId = GetUserId();
        if (userId is null) return Unauthorized();

        await db.CommentRatings.Where(r => r.CommentId == commentId && r.UserId == userId).ExecuteDeleteAsync();
        return Ok(await db.GetCommentRatingAsync(commentId, userId));
    }

    // ========== REPUTACJA ==========

    [HttpGet("users/{userId:guid}/reputation")]
    [AllowAnonymous]
    public async Task<IActionResult> GetReputation(Guid userId)
    {
        var exists = await db.Users.AnyAsync(u => u.Id == userId && u.DeletedAt == null);
        if (!exists)
            return NotFound(new { error = "Nie znaleziono użytkownika." });

        return Ok(await db.GetReputationAsync(userId));
    }

    // ========== ZASADY ==========

    // null = można głosować; w przeciwnym razie odpowiedź z powodem odmowy
    private async Task<IActionResult?> CheckCanVoteAsync(Guid userId, Guid authorId, string what)
    {
        if (userId == authorId)
            return StatusCode(StatusCodes.Status403Forbidden, new { error = $"Nie możesz oceniać własnych {what}." });

        if (await db.IsMutedAsync(userId, DateTime.UtcNow))
            return StatusCode(StatusCodes.Status403Forbidden, new { error = "Jesteś wyciszony – nie możesz teraz oceniać." });

        return null;
    }

    // dwa równoczesne pierwsze głosy tej samej osoby -> drugi trafi na klucz główny (PostId/CommentId + UserId)
    private async Task<bool> TrySaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }

    private Guid? GetUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}
