using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Text.RegularExpressions;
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
    private const int ListExcerptLength = 300;   // strona główna i tak skraca treść do 160 znaków
    public static readonly int[] PageSizes = [10, 20, 50];

    [HttpGet]
    [AllowAnonymous]
    // Lista jest dzielona na strony (raport bezpieczeństwa F-02): bez tego jedno żądanie zwracało wszystkie posty.
    // Kategoria jest filtrowana tutaj, a nie we frontendzie – inaczej filtr działałby tylko na bieżącej stronie.
    public async Task<IActionResult> GetPosts([FromQuery] string? search, [FromQuery] Guid? categoryId = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        if (page < 1)
            return BadRequest(new { message = "Numer strony musi być większy od zera." });
        if (!PageSizes.Contains(pageSize))
            return BadRequest(new { message = "Liczba postów na stronę może wynosić 10, 20 albo 50." });

        var me = CurrentUserId();

        var query = db.Posts
            .AsNoTracking()
            .Where(p => p.DeletedAt == null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // lower() w SQLite nie zmienia polskich znaków (Ł, Ż, Ś...), dlatego REGEXP,
            // który EF Core wykonuje w .NET; Escape sprawia, że szukamy zwykłego tekstu
            var pattern = "(?i)" + Regex.Escape(search.Trim());
            query = query.Where(p =>
                Regex.IsMatch(p.Title, pattern) ||
                Regex.IsMatch(p.Content, pattern));
        }

        if (categoryId is { } category)
            query = query.Where(p => p.CategoryId == category);

        var totalCount = await query.CountAsync();

        // Liczone jako long: przy bardzo dużym numerze strony (page - 1) * pageSize nie mieści się w int,
        // wychodziła liczba ujemna i zamiast pustej listy wracały pierwsze posty.
        var skip = (long)(page - 1) * pageSize;
        if (skip >= totalCount)
            return Ok(new { items = Array.Empty<object>(), totalCount, page, pageSize });

        var posts = await query
            .OrderByDescending(p => p.IsPinned)
            .ThenByDescending(p => p.CreatedAt)
            .ThenBy(p => p.Id)   // stała kolejność postów z tą samą datą – żaden nie przeskoczy między stronami
            .Skip((int)skip)
            .Take(pageSize)
            .Select(p => new
            {
                p.Id,
                p.Title,
                // lista pokazuje tylko początek treści, więc nie wysyłamy całych postów
                Content = p.Content.Length > ListExcerptLength ? p.Content.Substring(0, ListExcerptLength) : p.Content,
                p.CreatedAt,
                p.IsPinned,
                p.IsLocked,

                Author = p.Author.Username,
                AuthorId = p.AuthorId,
                AuthorAvatarFilename = p.Author.AvatarFilename,

                Category = p.Category.Name,

                Comments = p.Comments.Count(c => c.DeletedAt == null),

                Upvotes = p.Ratings.Count(r => r.Value > 0),
                Downvotes = p.Ratings.Count(r => r.Value < 0),
                Score = p.Ratings.Sum(r => (int)r.Value),
                MyVote = p.Ratings.Where(r => r.UserId == me).Select(r => (int?)r.Value).FirstOrDefault()
            })
            .ToListAsync();

        return Ok(new { items = posts, totalCount, page, pageSize });
    }

    [HttpGet("{id:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPost(Guid id)
    {
        var me = CurrentUserId();

        var post = await db.Posts
            .AsNoTracking()
            .Where(p =>
                p.Id == id &&
                p.DeletedAt == null)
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

                Comments = p.Comments.Count(c => c.DeletedAt == null),

                Upvotes = p.Ratings.Count(r => r.Value > 0),
                Downvotes = p.Ratings.Count(r => r.Value < 0),
                Score = p.Ratings.Sum(r => (int)r.Value),
                MyVote = p.Ratings.Where(r => r.UserId == me).Select(r => (int?)r.Value).FirstOrDefault()
            })
            .FirstOrDefaultAsync();

        if (post == null)
        {
            return NotFound(new { message = "Nie znaleziono posta." });
        }

        return Ok(post);
    }

    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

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

    [HttpPost]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    public async Task<IActionResult> CreatePost([FromBody] CreatePostRequest request)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdValue, out var userId))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return BadRequest(new { message = "Podaj tytuł posta." });
        }

        if (request.Title.Trim().Length > 200)
        {
            return BadRequest(new { message = "Tytuł jest za długi." });
        }

        if (string.IsNullOrWhiteSpace(request.Content))
        {
            return BadRequest(new { message = "Podaj treść posta." });
        }

        if (request.Content.Trim().Length > CreatePostRequest.MaxContentLength)
        {
            return BadRequest(new { message = $"Treść posta może mieć maksymalnie {CreatePostRequest.MaxContentLength} znaków." });
        }

        var categoryExists = await db.Categories
            .AnyAsync(c => c.Id == request.CategoryId);

        if (!categoryExists)
        {
            return BadRequest(new { message = "Nieprawidłowa kategoria." });
        }

        var userExists = await db.Users
            .AnyAsync(u =>
                u.Id == userId &&
                u.DeletedAt == null);

        if (!userExists)
            return Unauthorized();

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
            });
    }
}

public class CreatePostRequest
{
    // bez limitu jeden użytkownik mógłby zapychać bazę i spowalniać listę postów (raport bezpieczeństwa F-02)
    public const int MaxContentLength = 10_000;

    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
}