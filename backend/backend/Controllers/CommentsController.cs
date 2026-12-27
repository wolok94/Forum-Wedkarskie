using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using backend.Data;
using backend.Entities;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/posts/{postId:guid}/comments")]
public class CommentsController(ForumDbContext db) : ControllerBase
{
    // =====================================
    // POBIERANIE KOMENTARZY
    // =====================================

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetComments(Guid postId)
    {
        var me = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : (Guid?)null;

        var postExists = await db.Posts
            .AnyAsync(p =>
                p.Id == postId &&
                p.DeletedAt == null
            );

        if (!postExists)
        {
            return NotFound(new
            {
                message = "Nie znaleziono posta."
            });
        }

        var comments = await db.Comments
            .AsNoTracking()
            .Where(c =>
                c.PostId == postId &&
                c.DeletedAt == null
            )
            .OrderBy(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.PostId,
                c.Content,
                c.CreatedAt,
                c.UpdatedAt,

                Author = c.Author.Username,
                AuthorId = c.AuthorId,
                AuthorAvatarFilename = c.Author.AvatarFilename,

                Upvotes = c.Ratings.Count(r => r.Value > 0),
                Downvotes = c.Ratings.Count(r => r.Value < 0),
                Score = c.Ratings.Sum(r => (int)r.Value),
                MyVote = c.Ratings.Where(r => r.UserId == me).Select(r => (int?)r.Value).FirstOrDefault()
            })
            .ToListAsync();

        return Ok(comments);
    }

    // =====================================
    // DODAWANIE KOMENTARZA
    // =====================================

    [HttpPost]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    public async Task<IActionResult> CreateComment(
        Guid postId,
        [FromBody] CreateCommentRequest request)
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier
        );

        if (!Guid.TryParse(userIdValue, out var userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Content))
        {
            return BadRequest(new
            {
                message = "Komentarz nie może być pusty."
            });
        }

        if (request.Content.Trim().Length > CreateCommentRequest.MaxContentLength)
        {
            return BadRequest(new
            {
                message = $"Komentarz może mieć maksymalnie {CreateCommentRequest.MaxContentLength} znaków."
            });
        }

        var post = await db.Posts
            .FirstOrDefaultAsync(p =>
                p.Id == postId &&
                p.DeletedAt == null
            );

        if (post == null)
        {
            return NotFound(new
            {
                message = "Nie znaleziono posta."
            });
        }

        if (post.IsLocked)
        {
            return BadRequest(new
            {
                message = "Komentowanie tego posta jest zablokowane."
            });
        }

        var user = await db.Users
            .FirstOrDefaultAsync(u =>
                u.Id == userId &&
                u.DeletedAt == null
            );

        if (user == null)
            return Unauthorized();

        // wyciszony użytkownik może czytać forum, ale nie może pisać
        if (await db.IsMutedAsync(userId, DateTime.UtcNow))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Jesteś wyciszony – nie możesz teraz dodawać komentarzy."
            });
        }

        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            PostId = postId,
            AuthorId = userId,
            Content = request.Content.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        db.Comments.Add(comment);

        await db.SaveChangesAsync();

        return StatusCode(201, new
        {
            comment.Id,
            comment.PostId,
            comment.Content,
            comment.CreatedAt,

            Author = user.Username,
            AuthorId = user.Id,
            AuthorAvatarFilename = user.AvatarFilename,

            Upvotes = 0,
            Downvotes = 0,
            Score = 0,
            MyVote = (int?)null
        });
    }
}

public class CreateCommentRequest
{
    public const int MaxContentLength = 2_000;   // raport bezpieczeństwa F-02

    public string Content { get; set; } = string.Empty;
}