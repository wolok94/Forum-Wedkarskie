using System.Security.Claims;
using backend.Data;
using backend.Entities;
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
                AuthorAvatarFilename = c.Author.AvatarFilename
            })
            .ToListAsync();

        return Ok(comments);
    }

    // =====================================
    // DODAWANIE KOMENTARZA
    // =====================================

    [HttpPost]
    [Authorize]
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
            AuthorAvatarFilename = user.AvatarFilename
        });
    }
}

public class CreateCommentRequest
{
    public string Content { get; set; } = string.Empty;
}