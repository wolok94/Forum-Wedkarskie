using System.Security.Claims;
using System.Text.RegularExpressions;
using backend.Data;
using backend.DTOs.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/profile")]
[Authorize]
public class ProfileController(
    ForumDbContext db,
    IWebHostEnvironment environment
) : ControllerBase
{
    private const long MaxAvatarSize = 2 * 1024 * 1024;

    private string AvatarDirectory =>
        Path.Combine(
            environment.ContentRootPath,
            "uploads",
            "avatars"
        );

    // ==========================================
    // POBIERANIE PROFILU
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> GetProfile()
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var user = await db.Users
            .AsNoTracking()
            .Where(u =>
                u.Id == userId.Value &&
                u.DeletedAt == null
            )
            .Select(u => new
            {
                u.Id,
                u.Username,
                u.Bio,
                u.AvatarFilename
            })
            .FirstOrDefaultAsync();

        if (user == null)
        {
            return NotFound(new
            {
                message = "Nie znaleziono użytkownika."
            });
        }

        return Ok(user);
    }

    // ==========================================
    // EDYCJA NICKU I OPISU
    // ==========================================

    [HttpPut]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateProfileRequest request)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var user = await db.Users
            .FirstOrDefaultAsync(u =>
                u.Id == userId.Value &&
                u.DeletedAt == null
            );

        if (user == null)
        {
            return NotFound(new
            {
                message = "Nie znaleziono użytkownika."
            });
        }

        var username = request.Username?.Trim();

        if (string.IsNullOrWhiteSpace(username))
        {
            return BadRequest(new
            {
                message = "Nick nie może być pusty."
            });
        }

        if (!Regex.IsMatch(username, RegisterRequest.UsernamePattern))
        {
            return BadRequest(new
            {
                message = RegisterRequest.UsernameError
            });
        }

        var bio = request.Bio?.Trim();

        if (bio?.Length > 500)
        {
            return BadRequest(new
            {
                message = "Opis może mieć maksymalnie 500 znaków."
            });
        }

        var usernameExists = await db.Users.AnyAsync(u =>
            // także usunięte konta: ich nick nadal zajmuje unikalny indeks w bazie
            u.Id != userId.Value &&
            u.Username.ToLower() == username.ToLower()
        );

        if (usernameExists)
        {
            return Conflict(new
            {
                message = "Ten nick jest już zajęty."
            });
        }

        user.Username = username;
        user.Bio = bio;

        await db.SaveChangesAsync();

        return Ok(new
        {
            user.Id,
            user.Username,
            user.Bio,
            user.AvatarFilename
        });
    }

    // ==========================================
    // PRZESYŁANIE AWATARA
    // ==========================================

    [HttpPost("avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> UploadAvatar(
        [FromForm] AvatarUploadRequest request)
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var file = request.File;

        if (file == null || file.Length == 0)
        {
            return BadRequest(new
            {
                message = "Wybierz zdjęcie profilowe."
            });
        }

        if (file.Length > MaxAvatarSize)
        {
            return BadRequest(new
            {
                message = "Maksymalny rozmiar awatara to 2 MB."
            });
        }

        var user = await db.Users
            .FirstOrDefaultAsync(u =>
                u.Id == userId.Value &&
                u.DeletedAt == null
            );

        if (user == null)
        {
            return NotFound(new
            {
                message = "Nie znaleziono użytkownika."
            });
        }

        using var memory = new MemoryStream();

        await file.CopyToAsync(memory);

        var bytes = memory.ToArray();

        var extension = DetectImageType(bytes);

        if (extension == null)
        {
            return BadRequest(new
            {
                message = "Dozwolone formaty: JPG, PNG, WebP."
            });
        }

        Directory.CreateDirectory(AvatarDirectory);

        var filename = $"{Guid.NewGuid():N}{extension}";

        var filePath = Path.Combine(
            AvatarDirectory,
            filename
        );

        var previousAvatar = user.AvatarFilename;

        await System.IO.File.WriteAllBytesAsync(
            filePath,
            bytes
        );

        try
        {
            user.AvatarFilename = filename;

            await db.SaveChangesAsync();
        }
        catch
        {
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            throw;
        }

        // Usunięcie poprzedniego zdjęcia
        // po zapisaniu nowego awatara

        if (!string.IsNullOrWhiteSpace(previousAvatar))
        {
            var previousFilename =
                Path.GetFileName(previousAvatar);

            var oldPath = Path.Combine(
                AvatarDirectory,
                previousFilename
            );

            try
            {
                if (System.IO.File.Exists(oldPath))
                {
                    System.IO.File.Delete(oldPath);
                }
            }
            catch (IOException)
            {
                // Nowy awatar jest już zapisany.
                // Nie przerywamy operacji.
            }
            catch (UnauthorizedAccessException)
            {
                // Brak uprawnień do usunięcia starego pliku.
            }
        }

        return Ok(new
        {
            message = "Awatar został pomyślnie zmieniony.",
            avatarFilename = filename
        });
    }

    // ==========================================
    // POBIERANIE AWATARA
    // ==========================================

    [HttpGet("avatar/{userId:guid}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetAvatar(Guid userId)
    {
        var avatarFilename = await db.Users
            .AsNoTracking()
            .Where(u =>
                u.Id == userId &&
                u.DeletedAt == null
            )
            .Select(u => u.AvatarFilename)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(avatarFilename))
        {
            return NotFound();
        }

        var filename = Path.GetFileName(avatarFilename);

        var filePath = Path.Combine(
            AvatarDirectory,
            filename
        );

        if (!System.IO.File.Exists(filePath))
        {
            return NotFound();
        }

        var extension = Path.GetExtension(filename)
            .ToLowerInvariant();

        var contentType = extension switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };

        if (contentType == null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";

        return PhysicalFile(filePath, contentType);
    }

    // ==========================================
    // HISTORIA POSTÓW UŻYTKOWNIKA
    // ==========================================

    [HttpGet("posts")]
    public async Task<IActionResult> GetMyPosts()
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var posts = await db.Posts
            .AsNoTracking()
            .Where(p =>
                p.AuthorId == userId.Value &&
                p.DeletedAt == null
            )
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.CreatedAt,
                Category = p.Category.Name,
                Score = p.Ratings.Sum(r => (int)r.Value)
            })
            .ToListAsync();

        return Ok(posts);
    }

    // ==========================================
    // HISTORIA KOMENTARZY UŻYTKOWNIKA
    // ==========================================

    [HttpGet("comments")]
    public async Task<IActionResult> GetMyComments()
    {
        var userId = GetUserId();

        if (userId == null)
            return Unauthorized();

        var comments = await db.Comments
            .AsNoTracking()
            .Where(c =>
                c.AuthorId == userId.Value &&
                c.DeletedAt == null &&
                c.Post.DeletedAt == null
            )
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.Content,
                c.CreatedAt,
                c.PostId,
                PostTitle = c.Post.Title,
                Score = c.Ratings.Sum(r => (int)r.Value)
            })
            .ToListAsync();

        return Ok(comments);
    }

    // ==========================================
    // WERYFIKACJA FORMATU ZDJĘCIA
    // ==========================================

    private static string? DetectImageType(byte[] bytes)
    {
        // PNG

        byte[] pngSignature =
        {
            137, 80, 78, 71,
            13, 10, 26, 10
        };

        if (bytes.AsSpan().StartsWith(pngSignature))
        {
            return ".png";
        }

        // JPG / JPEG

        byte[] jpgSignature =
        {
            255, 216, 255
        };

        if (bytes.AsSpan().StartsWith(jpgSignature))
        {
            return ".jpg";
        }

        // WebP

        if (bytes.Length >= 12 &&
            bytes[0] == 82 &&
            bytes[1] == 73 &&
            bytes[2] == 70 &&
            bytes[3] == 70 &&
            bytes[8] == 87 &&
            bytes[9] == 69 &&
            bytes[10] == 66 &&
            bytes[11] == 80)
        {
            return ".webp";
        }

        return null;
    }

    // ==========================================
    // POBIERANIE ID Z TOKENA JWT
    // ==========================================

    private Guid? GetUserId()
    {
        var id = User.FindFirstValue(
            ClaimTypes.NameIdentifier
        );

        return Guid.TryParse(id, out var userId)
            ? userId
            : null;
    }
}

// ==========================================
// DTO EDYCJI PROFILU
// ==========================================

public class UpdateProfileRequest
{
    public string Username { get; set; } = string.Empty;

    public string? Bio { get; set; }
}

// ==========================================
// DTO PRZESYŁANIA AWATARA
// ==========================================

public class AvatarUploadRequest
{
    public IFormFile? File { get; set; }
}