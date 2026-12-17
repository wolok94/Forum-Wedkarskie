using System.Security.Claims;
using backend.Data;
using backend.DTOs.Account;
using backend.Entities;
using backend.Services;
using backend.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace backend.Controllers;

// Wspólne elementy kontrolerów zarządzających kontem zalogowanego użytkownika.
public abstract class AccountControllerBase(ForumDbContext db) : ControllerBase
{
    protected ForumDbContext Db => db;
    protected string ClientIp => HttpContext.GetClientIp();

    // identyfikator bieżącej sesji (z access tokenu)
    protected string? CurrentJti => User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

    protected async Task<User?> FindCurrentUserAsync()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(id, out var userId)) return null;

        return await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.DeletedAt == null);
    }

    protected static AccountInfoResponse Info(User user) => new(user.Email, user.TwoFactorEnabled);

    // Mapuje wynik kroku "potwierdź kodem" na odpowiedź HTTP; null = kod poprawny, można kontynuować.
    protected IActionResult? StepUpResponse(StepUpResult result) => result.Status switch
    {
        StepUpStatus.Verified => null,
        StepUpStatus.CodeSent => Accepted(new CodeRequiredResponse(result.MaskedEmail!)),
        _ => FailureResponse(result.Error, result.RetryAfterSeconds)
    };

    protected IActionResult FailureResponse(string? error, int? retryAfterSeconds) =>
        retryAfterSeconds is { } wait
            ? StatusCode(StatusCodes.Status429TooManyRequests, new { error, retryAfterSeconds = wait })
            : BadRequest(new { error });
}
