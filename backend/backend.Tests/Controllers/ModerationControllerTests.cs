using backend.Controllers;
using backend.DTOs.Moderation;
using backend.Entities;
using backend.Entities.Enums;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Controllers;

public class ModerationControllerTests : DatabaseTest
{
    private ModerationController Controller(User user, string role = "moderator") =>
        SignIn(new ModerationController(NewDb()), user, role);

    private static ApplySanctionRequest Request(SanctionType type, int? minutes = null) =>
        new() { SanctionTypeId = type.Id, Reason = "  Spam  ", DurationMinutes = minutes };

    private async Task<(User User, User Moderator)> PeopleAsync() =>
        (await AddUserAsync("ukarany"), await AddUserAsync("mod", Role.ModeratorId));

    // ===== nakładanie sankcji =====

    [Fact]
    public async Task Apply_UsesDefaultDurationOfSanctionType()
    {
        var (user, moderator) = await PeopleAsync();

        var result = await Controller(moderator)
            .Apply(user.Id, Request(await AddSanctionTypeAsync(SanctionKind.Mute, defaultMinutes: 60)));

        Assert.Equal(200, result.Status());
        var sanction = await NewDb().UserSanctions.SingleAsync();
        Assert.Equal(moderator.Id, sanction.IssuedById);
        Assert.Equal("Spam", sanction.Reason);
        Assert.Equal(sanction.StartsAt.AddMinutes(60), sanction.ExpiresAt);
    }

    [Fact]
    public async Task Apply_CustomDurationOverridesDefault_AndMissingDurationMeansPermanent()
    {
        var (user, moderator) = await PeopleAsync();
        var permanentBan = await AddSanctionTypeAsync(SanctionKind.Ban, defaultMinutes: null);

        await Controller(moderator).Apply(user.Id, Request(permanentBan, minutes: 5));
        await Controller(moderator).Apply(user.Id, Request(permanentBan));

        var sanctions = await NewDb().UserSanctions.OrderBy(s => s.StartsAt).ToListAsync();
        Assert.Equal(sanctions[0].StartsAt.AddMinutes(5), sanctions[0].ExpiresAt);
        Assert.Null(sanctions[1].ExpiresAt);
    }

    [Theory]
    [InlineData(SanctionKind.Ban, false)]
    [InlineData(SanctionKind.Mute, true)]
    public async Task Apply_BanEndsSessions_MuteDoesNot(SanctionKind kind, bool sessionStaysActive)
    {
        var (user, moderator) = await PeopleAsync();
        await Sessions().StartAsync(user.Id, user.Username, "user", Ip);
        var jti = (await NewDb().UserSessions.SingleAsync()).Jti;

        await Controller(moderator).Apply(user.Id, Request(await AddSanctionTypeAsync(kind)));

        Assert.Equal(sessionStaysActive, await Sessions().IsActiveAsync(jti, user.Id, "user"));
    }

    [Theory]
    [InlineData("moderator", "user", 200)]
    [InlineData("moderator", "moderator", 403)]
    [InlineData("moderator", "admin", 403)]
    [InlineData("admin", "user", 200)]
    [InlineData("admin", "moderator", 200)]
    [InlineData("admin", "admin", 403)]
    public async Task Apply_RespectsRoleHierarchy(string callerRole, string targetRole, int expectedStatus)
    {
        var roles = new Dictionary<string, Guid>
        {
            ["user"] = Role.UserId, ["moderator"] = Role.ModeratorId, ["admin"] = Role.AdminId
        };
        var caller = await AddUserAsync("karzacy", roles[callerRole]);
        var target = await AddUserAsync("karany", roles[targetRole]);

        var result = await Controller(caller, callerRole)
            .Apply(target.Id, Request(await AddSanctionTypeAsync(SanctionKind.Mute)));

        Assert.Equal(expectedStatus, result.Status());
        Assert.Equal(expectedStatus == 200 ? 1 : 0, await NewDb().UserSanctions.CountAsync());
    }

    [Fact]
    public async Task Apply_ToYourselfUnknownUserOrWithUnknownType_Fails()
    {
        var (user, moderator) = await PeopleAsync();
        var type = await AddSanctionTypeAsync(SanctionKind.Mute);

        Assert.Equal(400, (await Controller(moderator).Apply(moderator.Id, Request(type))).Status());
        Assert.Equal(404, (await Controller(moderator).Apply(Guid.NewGuid(), Request(type))).Status());
        Assert.Equal(400, (await Controller(moderator)
            .Apply(user.Id, new() { SanctionTypeId = Guid.NewGuid(), Reason = "x" })).Status());
    }

    // ===== cofanie sankcji =====

    [Fact]
    public async Task Revoke_EndsSanctionOnce()
    {
        var (user, moderator) = await PeopleAsync();
        var sanction = await AddSanctionAsync(user, moderator, SanctionKind.Ban);

        Assert.Equal(204, (await Controller(moderator).Revoke(sanction.Id)).Status());
        Assert.NotNull((await NewDb().UserSanctions.SingleAsync()).RevokedAt);

        Assert.Equal(409, (await Controller(moderator).Revoke(sanction.Id)).Status());
        Assert.Equal(404, (await Controller(moderator).Revoke(Guid.NewGuid())).Status());
    }

    // Raport bezpieczeństwa F-05: cofanie musi mieć te same zasady co nakładanie.
    [Theory]
    [InlineData("moderator", "user", 204)]
    [InlineData("moderator", "moderator", 403)]
    [InlineData("admin", "user", 204)]
    [InlineData("admin", "moderator", 204)]
    public async Task Revoke_RespectsRoleHierarchy_AndRecordsWhoRevoked(string callerRole, string targetRole, int expectedStatus)
    {
        var roles = new Dictionary<string, Guid> { ["user"] = Role.UserId, ["moderator"] = Role.ModeratorId, ["admin"] = Role.AdminId };
        var caller = await AddUserAsync("cofajacy", roles[callerRole]);
        var target = await AddUserAsync("ukarany", roles[targetRole]);
        var admin = await AddUserAsync("szef", Role.AdminId);
        var sanction = await AddSanctionAsync(target, admin, SanctionKind.Mute);

        Assert.Equal(expectedStatus, (await Controller(caller, callerRole).Revoke(sanction.Id)).Status());

        var saved = await NewDb().UserSanctions.SingleAsync();
        Assert.Equal(expectedStatus == 204 ? caller.Id : null, saved.RevokedById);
        Assert.Equal(expectedStatus == 204, saved.RevokedAt is not null);
    }

    [Fact]
    public async Task Revoke_OwnSanction_Returns403()
    {
        var moderator = await AddUserAsync("mod", Role.ModeratorId);
        var sanction = await AddSanctionAsync(moderator, await AddUserAsync("szef", Role.AdminId), SanctionKind.Mute);

        Assert.Equal(403, (await Controller(moderator).Revoke(sanction.Id)).Status());
        Assert.Null((await NewDb().UserSanctions.SingleAsync()).RevokedAt);
    }

    // ===== listy =====

    [Fact]
    public async Task GetUsers_ShowsActiveSanctionsAndVisiblePostCount()
    {
        var (user, moderator) = await PeopleAsync();
        await AddPostAsync(user);
        await AddPostAsync(user, deletedAt: DateTime.UtcNow);
        await AddSanctionAsync(user, moderator, SanctionKind.Mute);
        await AddSanctionAsync(user, moderator, SanctionKind.Ban, revoked: true);

        var row = (await Controller(moderator).GetUsers("ukarany")).Body()[0];

        Assert.Equal(1, row.GetProperty("postCount").GetInt32());
        Assert.True(row.GetProperty("isMuted").GetBoolean());
        Assert.False(row.GetProperty("isBanned").GetBoolean());
        Assert.Equal(1, row.GetProperty("activeSanctions").GetArrayLength());
    }

    [Theory]
    [InlineData(null, new[] { "Ania", "Marek", "mod" })]
    [InlineData(" MAR ", new[] { "Marek" })]
    [InlineData("xyz", new string[0])]
    public async Task GetUsers_FiltersByNameAndHidesDeleted(string? search, string[] expected)
    {
        var moderator = await AddUserAsync("mod", Role.ModeratorId);
        await AddUserAsync("Marek");
        await AddUserAsync("Ania");
        await AddUserAsync("Marian_usuniety", deletedAt: DateTime.UtcNow);

        Assert.Equal(expected, (await Controller(moderator).GetUsers(search)).Column("username"));
    }

    [Fact]
    public async Task GetHistory_ReturnsAllSanctionsOfUser_NewestFirst()
    {
        var (user, moderator) = await PeopleAsync();
        await AddSanctionAsync(user, moderator, SanctionKind.Mute, startsIn: TimeSpan.FromDays(-5), revoked: true);
        await AddSanctionAsync(user, moderator, SanctionKind.Ban);

        var result = await Controller(moderator).GetHistory(user.Id);

        Assert.Equal(["Ban", "Mute"], result.Column("kind"));
        Assert.Equal(["mod", "mod"], result.Column("issuedBy"));
    }

    [Fact]
    public async Task GetSanctionTypes_ReturnsKindAsText()
    {
        var (_, moderator) = await PeopleAsync();
        await AddSanctionTypeAsync(SanctionKind.Ban);

        Assert.Equal(["Ban"], (await Controller(moderator).GetSanctionTypes()).Column("kind"));
    }
}
