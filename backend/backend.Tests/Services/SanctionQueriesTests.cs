using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Tests.TestInfrastructure;

namespace backend.Tests.Services;

public class SanctionQueriesTests : DatabaseTest
{
    private async Task<(User User, User Moderator)> PeopleAsync() =>
        (await AddUserAsync("ukarany"), await AddUserAsync("mod", Role.ModeratorId));

    private Task<bool> IsMutedAsync(User user) => NewDb().IsMutedAsync(user.Id, DateTime.UtcNow);
    private Task<string?> BanMessageAsync(User user) => NewDb().GetBanMessageAsync(user.Id, DateTime.UtcNow);

    [Fact]
    public async Task ActiveMute_MutesOnlyPunishedUser()
    {
        var (user, moderator) = await PeopleAsync();
        await AddSanctionAsync(user, moderator, SanctionKind.Mute);

        Assert.True(await IsMutedAsync(user));
        Assert.False(await IsMutedAsync(moderator));
        Assert.Null(await BanMessageAsync(user));   // wyciszenie to nie ban
    }

    [Fact]
    public async Task ExpiredRevokedOrFutureSanction_IsNotActive()
    {
        var (user, moderator) = await PeopleAsync();
        foreach (var kind in new[] { SanctionKind.Mute, SanctionKind.Ban })
        {
            await AddSanctionAsync(user, moderator, kind, expiresIn: TimeSpan.FromMinutes(-1));
            await AddSanctionAsync(user, moderator, kind, revoked: true);
            await AddSanctionAsync(user, moderator, kind, startsIn: TimeSpan.FromHours(1));
        }

        Assert.False(await IsMutedAsync(user));
        Assert.Null(await BanMessageAsync(user));
    }

    [Fact]
    public async Task BanMessage_ForTemporaryBans_ShowsLatestEndDate()
    {
        var (user, moderator) = await PeopleAsync();
        await AddSanctionAsync(user, moderator, SanctionKind.Ban, expiresIn: TimeSpan.FromDays(1));
        var longest = await AddSanctionAsync(user, moderator, SanctionKind.Ban, expiresIn: TimeSpan.FromDays(7));

        Assert.Equal($"Konto jest zablokowane do {longest.ExpiresAt:yyyy-MM-dd HH:mm} UTC.", await BanMessageAsync(user));
    }

    [Fact]
    public async Task BanMessage_PermanentBanWinsOverTemporaryOne()
    {
        var (user, moderator) = await PeopleAsync();
        await AddSanctionAsync(user, moderator, SanctionKind.Ban);
        await AddSanctionAsync(user, moderator, SanctionKind.Ban, permanent: true);

        Assert.Equal("Konto zostało zablokowane na stałe.", await BanMessageAsync(user));
    }
}
