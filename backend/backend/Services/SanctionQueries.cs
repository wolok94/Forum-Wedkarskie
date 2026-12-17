using backend.Data;
using backend.Entities;
using backend.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public static class SanctionQueries
{
    public static IQueryable<UserSanction> Active(this IQueryable<UserSanction> q, DateTime now) =>
        q.Where(s => s.RevokedAt == null && s.StartsAt <= now && (s.ExpiresAt == null || s.ExpiresAt > now));

    public static Task<bool> IsMutedAsync(this ForumDbContext db, Guid userId, DateTime now) =>
        db.UserSanctions.Active(now)
            .AnyAsync(s => s.UserId == userId && s.SanctionType.Kind == SanctionKind.Mute);

    // komunikat dla zbanowanego użytkownika albo null, gdy nie ma aktywnego bana
    public static async Task<string?> GetBanMessageAsync(this ForumDbContext db, Guid userId, DateTime now)
    {
        var bans = await db.UserSanctions.Active(now)
            .Where(s => s.UserId == userId && s.SanctionType.Kind == SanctionKind.Ban)
            .Select(s => s.ExpiresAt)
            .ToListAsync();

        if (bans.Count == 0)
            return null;

        return bans.Any(e => e is null)
            ? "Konto zostało zablokowane na stałe."
            : $"Konto jest zablokowane do {bans.Max()!.Value:yyyy-MM-dd HH:mm} UTC.";
    }
}