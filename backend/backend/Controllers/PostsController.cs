using System.Security.Claims;
using backend.Data;
using backend.Entities;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/posts")]
public class PostsController(ForumDbContext db) : ControllerBase
{
    // =====================================
    // POBIERANIE WSZYSTKICH POSTÓW
    // =====================================

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetPosts()
    {
        var me = CurrentUserId();

        var posts = await db.Posts
            .AsNoTracking()
            .Where(p => p.DeletedAt == null)
            .OrderByDescending(p => p.IsPinned)
            .ThenByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Content,
                p.CreatedAt,
                p.IsPinned,
                p.IsLocked,

                Author = p.Author.Username,
                AuthorId = p.AuthorId,
                AuthorAvatarFilename = p.Author.AvatarFilename,

                Category = p.Category.Name,

                Comments = p.Comments.Count(
                    c => c.DeletedAt == null
                ),

                // oceny: 👍/👎 osobno, wynik netto i głos zalogowanego użytkownika (null = brak głosu)
                Upvotes = p.Ratings.Count(r => r.Value > 0),
                Downvotes = p.Ratings.Count(r => r.Value < 0),
                Score = p.Ratings.Sum(r => (int)r.Value),
                MyVote = p.Ratings.Where(r => r.UserId == me).Select(r => (int?)r.Value).FirstOrDefault()
            })
            .ToListAsync();

        return Ok(posts);
    }

    // =====================================
    // POBIERANIE JEDNEGO POSTA
    // =====================================

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPost(Guid id)
    {
        var me = CurrentUserId();

        var post = await db.Posts
            .AsNoTracking()
            .Where(p =>
                p.Id == id &&
                p.DeletedAt == null
            )
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Content,
                p.CreatedAt,
                p.UpdatedAt,
                p.IsPinned,
                p.IsLocked,

                Author = p.Author.Username,
                AuthorId = p.AuthorId,
                AuthorAvatarFilename = p.Author.AvatarFilename,

                Category = p.Category.Name,

                Comments = p.Comments.Count(
                    c => c.DeletedAt == null
                ),

                // oceny: 👍/👎 osobno, wynik netto i głos zalogowanego użytkownika (null = brak głosu)
                Upvotes = p.Ratings.Count(r => r.Value > 0),
                Downvotes = p.Ratings.Count(r => r.Value < 0),
                Score = p.Ratings.Sum(r => (int)r.Value),
                MyVote = p.Ratings.Where(r => r.UserId == me).Select(r => (int?)r.Value).FirstOrDefault()
            })
            .FirstOrDefaultAsync();

        if (post == null)
        {
            return NotFound(new
            {
                message = "Nie znaleziono posta."
            });
        }

        return Ok(post);
    }

    // endpointy są publiczne – gdy ktoś przyśle token, User jest i tak uzupełniony
    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    // =====================================
    // KATEGORIE
    // =====================================

    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<IActionResult> GetCategories()
    {
        var categories = await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Description
            })
            .ToListAsync();

        return Ok(categories);
    }

    // =====================================
    // TWORZENIE POSTA
    // =====================================

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreatePost(
        [FromBody] CreatePostRequest request)
    {
        var userIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier
        );

        if (!Guid.TryParse(userIdValue, out var userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new
            {
                message = "Podaj tytuł posta."
            });
        }

        if (request.Title.Trim().Length > 200)
        {
            return BadRequest(new
            {
                message = "Tytuł jest za długi."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Content))
        {
            return BadRequest(new
            {
                message = "Podaj treść posta."
            });
        }

        var categoryExists = await db.Categories
            .AnyAsync(c => c.Id == request.CategoryId);

        if (!categoryExists)
        {
            return BadRequest(new
            {
                message = "Nieprawidłowa kategoria."
            });
        }

        var userExists = await db.Users
            .AnyAsync(u =>
                u.Id == userId &&
                u.DeletedAt == null
            );

        if (!userExists)
            return Unauthorized();

        // wyciszony użytkownik może czytać forum, ale nie może pisać
        if (await db.IsMutedAsync(userId, DateTime.UtcNow))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                message = "Jesteś wyciszony – nie możesz teraz tworzyć postów."
            });
        }

        var post = new Post
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Content = request.Content.Trim(),
            CategoryId = request.CategoryId,
            AuthorId = userId,
            CreatedAt = DateTime.UtcNow,
            IsPinned = false,
            IsLocked = false
        };

        db.Posts.Add(post);

        await db.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetPost),
            new { id = post.Id },
            new
            {
                post.Id,
                post.Title,
                post.Content,
                post.CategoryId,
                post.CreatedAt
            }
        );
    }
}

public class CreatePostRequest
{
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
}