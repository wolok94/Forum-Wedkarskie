using System.Security.Claims;
using backend.Authorization;
using backend.Data;
using backend.DTOs.Moderation;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Route("api/moderation")]
[Authorize(Policy = Policies.ModeratorOrAdmin)]
public class ModerationController(ForumDbContext db) : ControllerBase
{
    [HttpGet("sanction-types")]
    public async Task<IActionResult> GetSanctionTypes() =>
        Ok(await db.SanctionTypes
            .OrderBy(s => s.Name)
            .Select(s => new SanctionTypeDto(s.Id, s.Name, s.Kind.ToString(), s.DefaultDurationMinutes))
            .ToListAsync());

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] string? search)
    {
        var now = DateTime.UtcNow;
        var query = db.Users.Where(u => u.DeletedAt == null);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(u => u.Username.ToLower().Contains(s));
        }

        var users = await query.OrderBy(u => u.Username)
            .Select(u => new
            {
                u.Id, u.Username, Role = u.Role.Name, u.CreatedAt,
                PostCount = u.Posts.Count(p => p.DeletedAt == null)
            })
            .ToListAsync();

        var ids = users.Select(u => u.Id).ToList();
        var active = await db.UserSanctions.Active(now)
            .Where(s => ids.Contains(s.UserId))
            .Select(s => new { s.UserId, s.Id, s.SanctionType.Kind, s.Reason, s.ExpiresAt })
            .ToListAsync();

        var result = users.Select(u =>
        {
            var list = active.Where(a => a.UserId == u.Id)
                .Select(a => new ActiveSanctionDto(a.Id, a.Kind.ToString(), a.Reason, a.ExpiresAt))
                .ToList();
            return new ModerationUserDto(u.Id, u.Username, u.Role, u.CreatedAt, u.PostCount,
                list.Any(a => a.Kind == nameof(SanctionKind.Mute)),
                list.Any(a => a.Kind == nameof(SanctionKind.Ban)), list);
        });

        return Ok(result);
    }

    [HttpGet("users/{userId:guid}/sanctions")]
    public async Task<IActionResult> GetHistory(Guid userId) =>
        Ok(await db.UserSanctions
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.StartsAt)
            .Select(s => new SanctionHistoryDto(s.Id, s.SanctionType.Name, s.SanctionType.Kind.ToString(),
                s.Reason, s.IssuedBy.Username, s.StartsAt, s.ExpiresAt, s.RevokedAt,
                s.RevokedBy != null ? s.RevokedBy.Username : null))
            .ToListAsync());

    [HttpPost("users/{userId:guid}/sanctions")]
    public async Task<IActionResult> Apply(Guid userId, ApplySanctionRequest request)
    {
        var moderatorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        if (userId == moderatorId)
            return BadRequest(new { error = "Nie możesz ukarać samego siebie." });

        var target = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
        if (target is null) return NotFound(new { error = "Nie znaleziono użytkownika." });

        if (!CanSanction(target.Role.Name))
            return StatusCode(403, new { error = "Nie masz uprawnień do ukarania tego użytkownika." });

        var type = await db.SanctionTypes.FirstOrDefaultAsync(t => t.Id == request.SanctionTypeId);
        if (type is null) return BadRequest(new { error = "Nieznany typ sankcji." });

        var now = DateTime.UtcNow;
        var minutes = request.DurationMinutes ?? type.DefaultDurationMinutes;

        var sanction = new UserSanction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            IssuedById = moderatorId,
            SanctionTypeId = type.Id,
            Reason = request.Reason.Trim(),
            StartsAt = now,
            ExpiresAt = minutes is null ? null : now.AddMinutes(minutes.Value)
        };
        db.UserSanctions.Add(sanction);

        if (type.Kind == SanctionKind.Ban)
        {
            var sessions = await db.UserSessions
                .Where(s => s.UserId == userId && s.RevokedAt == null).ToListAsync();
            foreach (var s in sessions) s.RevokedAt = now;
        }

        await db.SaveChangesAsync();
        return Ok(new ActiveSanctionDto(sanction.Id, type.Kind.ToString(), sanction.Reason, sanction.ExpiresAt));
    }

    [HttpDelete("sanctions/{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id)
    {
        var moderatorId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var sanction = await db.UserSanctions.Include(s => s.User).ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (sanction is null) return NotFound();

        // te same zasady co przy nakładaniu: inaczej moderator mógłby zdjąć karę nałożoną na siebie
        // albo na innego moderatora
        if (sanction.UserId == moderatorId)
            return StatusCode(403, new { error = "Nie możesz cofnąć własnej sankcji." });
        if (!CanSanction(sanction.User.Role.Name))
            return StatusCode(403, new { error = "Nie masz uprawnień do cofnięcia tej sankcji." });

        if (sanction.RevokedAt is not null) return Conflict(new { error = "Sankcja została już cofnięta." });

        sanction.RevokedAt = DateTime.UtcNow;
        sanction.RevokedById = moderatorId;
        await db.SaveChangesAsync();
        return NoContent();
    }

    // moderator karze tylko zwykłych użytkowników, administrator także moderatorów; administratorów nikt
    private bool CanSanction(string targetRole) =>
        targetRole == AppRoles.User || (User.IsInRole(AppRoles.Admin) && targetRole == AppRoles.Moderator);
}