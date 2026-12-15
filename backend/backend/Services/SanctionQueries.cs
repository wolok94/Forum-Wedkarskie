using backend.Entities;

namespace backend.Services;

public static class SanctionQueries
{
    public static IQueryable<UserSanction> Active(this IQueryable<UserSanction> q, DateTime now) =>
        q.Where(s => s.RevokedAt == null && s.StartsAt <= now && (s.ExpiresAt == null || s.ExpiresAt > now));
}