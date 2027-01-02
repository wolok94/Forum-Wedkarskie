using backend.Data;
using backend.Entities;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Data;

public class DatabaseTests : DatabaseTest
{
    // Ktoś zmienił encje i zapomniał o "dotnet ef migrations add" -> ten test to wyłapie.
    [Fact]
    public void Migrations_AreUpToDateWithEntities() =>
        Assert.False(NewDb().Database.HasPendingModelChanges());

    [Fact]
    public async Task Roles_AreCreatedWithDatabase() =>
        Assert.Equal(["admin", "moderator", "user"],
            await NewDb().Roles.OrderBy(r => r.Name).Select(r => r.Name).ToListAsync());

    [Fact]
    public async Task Database_RejectsDuplicateVoteAndInvalidVoteValue()
    {
        var author = await AddUserAsync("autor");
        var (a, b) = (await AddUserAsync("a"), await AddUserAsync("b"));
        var post = await AddPostAsync(author);
        await RatePostAsync(post, a, 1);

        await Assert.ThrowsAsync<DbUpdateException>(() => RatePostAsync(post, a, -1));
        await Assert.ThrowsAsync<DbUpdateException>(() => RatePostAsync(post, b, 5));
    }

    [Fact]
    public async Task Database_RejectsUnknownSecurityEventType()
    {
        var db = NewDb();
        db.AddSecurityEvent(null, "marek", "NIEZNANY_TYP", Ip);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SecurityEvent_TruncatesTooLongIpAddress()
    {
        var db = NewDb();
        db.AddSecurityEvent(null, "marek", SecurityEventTypes.LoginOk, new string('1', 100));
        await db.SaveChangesAsync();

        Assert.Equal(45, (await NewDb().SecurityEvents.SingleAsync()).IpAddress.Length);
    }

    // W Dockerze (Production) brakowało kategorii i rodzajów sankcji, więc nie dało się dodać posta ani nałożyć kary.
    [Fact]
    public async Task ReferenceData_AddsCategoriesAndSanctionTypesOnce_WithoutAnyAccounts()
    {
        await DatabaseSeeder.SeedReferenceDataAsync(NewDb());
        var (categories, types) = (await NewDb().Categories.CountAsync(), await NewDb().SanctionTypes.CountAsync());
        Assert.True(categories > 0 && types > 0);
        Assert.Equal(0, await NewDb().Users.CountAsync());

        await DatabaseSeeder.SeedReferenceDataAsync(NewDb());

        Assert.Equal((categories, types),
            (await NewDb().Categories.CountAsync(), await NewDb().SanctionTypes.CountAsync()));
    }

    [Fact]
    public async Task Seeder_FillsEmptyDatabase_AndDoesNothingSecondTime()
    {
        await DatabaseSeeder.SeedAsync(NewDb());
        var (users, posts) = (await NewDb().Users.CountAsync(), await NewDb().Posts.CountAsync());
        Assert.True(users > 0 && posts > 0);

        await DatabaseSeeder.SeedAsync(NewDb());

        Assert.Equal((users, posts), (await NewDb().Users.CountAsync(), await NewDb().Posts.CountAsync()));
    }
}
