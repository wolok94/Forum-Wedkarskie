using backend.Entities;
using backend.Entities.Enums;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Services;

public class SessionServiceTests : DatabaseTest
{
    private Task<bool> IsActiveAsync(UserSession session) => Sessions().IsActiveAsync(session.Jti, session.UserId, "user");

    private async Task<(User User, string RefreshToken, UserSession Session)> StartAsync()
    {
        var user = await AddUserAsync();
        var tokens = await Sessions().StartAsync(user.Id, user.Username, "user", Ip);
        return (user, tokens.RefreshToken, await NewDb().UserSessions.SingleAsync());
    }

    // ===== rozpoczęcie sesji =====

    [Fact]
    public async Task Start_SavesSessionAndLogsEvent()
    {
        var user = await AddUserAsync();

        var tokens = await Sessions().StartAsync(user.Id, user.Username, "user", Ip);

        var session = await NewDb().UserSessions.SingleAsync();
        Assert.Equal(user.Id, session.UserId);
        Assert.Null(session.RevokedAt);
        Assert.Equal(DateTime.UtcNow.AddDays(7), session.ExpiresAt, TimeSpan.FromMinutes(1));
        Assert.Equal(user.Id, tokens.Response.UserId);
        Assert.Equal("user", tokens.Response.Role);
        Assert.Equal([SecurityEventTypes.LoginOk], await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task Start_StoresOnlyHashOfRefreshToken()
    {
        var (_, refreshToken, session) = await StartAsync();

        var secret = refreshToken.Split('.')[1];
        Assert.NotEqual(secret, session.RefreshTokenHash);
        Assert.DoesNotContain(secret, session.RefreshTokenHash);
    }

    // ===== odświeżanie =====

    [Fact]
    public async Task Refresh_WithValidToken_ReturnsNewTokenForSameSession()
    {
        var (user, oldToken, session) = await StartAsync();

        var result = await Sessions().RefreshAsync(oldToken, Ip);

        Assert.True(result.Success);
        Assert.NotEqual(oldToken, result.Tokens!.RefreshToken);
        Assert.Equal(session.Id, (await NewDb().UserSessions.SingleAsync()).Id);
        Assert.Contains(SecurityEventTypes.TokenRefreshed, await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task Refresh_ExtendsSession()
    {
        var (_, token, _) = await StartAsync();
        await NewDb().UserSessions.ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.ExpiresAt, DateTime.UtcNow.AddHours(1)));

        await Sessions().RefreshAsync(token, Ip);

        var expiresAt = (await NewDb().UserSessions.SingleAsync()).ExpiresAt;
        Assert.Equal(DateTime.UtcNow.AddDays(7), expiresAt, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Refresh_WithAlreadyUsedToken_RevokesSession()
    {
        // ktoś skopiował token: prawowity właściciel już go wymienił, więc stara kopia = kradzież
        var (user, stolen, session) = await StartAsync();
        var current = (await Sessions().RefreshAsync(stolen, Ip)).Tokens!.RefreshToken;

        var reused = await Sessions().RefreshAsync(stolen, Ip);

        Assert.False(reused.Success);
        Assert.True(reused.ClearCookie);
        Assert.False(await IsActiveAsync(session));
        Assert.Contains(SecurityEventTypes.TokenReuseDetected, await EventsOfAsync(user.Id));
        Assert.False((await Sessions().RefreshAsync(current, Ip)).Success);   // nowy token też przestaje działać
    }

    [Fact]
    public async Task Refresh_WhenAnotherTabWonTheRace_KeepsSessionAndCookie()
    {
        // pierwszy kontekst wczytał sesję, zanim druga karta wymieniła token
        var (_, token, session) = await StartAsync();
        var slowTab = NewDb();
        await slowTab.UserSessions.SingleAsync();
        await Sessions().RefreshAsync(token, Ip);

        var result = await Sessions(slowTab).RefreshAsync(token, Ip);

        Assert.False(result.Success);
        Assert.False(result.ClearCookie);
        Assert.True(await IsActiveAsync(session));
    }

    [Theory]
    [InlineData("")]
    [InlineData("bez-kropki")]
    [InlineData(".sekret")]
    [InlineData("to-nie-guid.sekret")]
    [InlineData("0123456789abcdef0123456789abcdef.")]
    [InlineData("0123456789abcdef0123456789abcdef.sekret")]   // poprawny format, nieznana sesja
    public async Task Refresh_WithMalformedOrUnknownToken_Fails(string token)
    {
        var result = await Sessions().RefreshAsync(token, Ip);

        Assert.False(result.Success);
        Assert.Null(result.Tokens);
    }

    [Fact]
    public async Task Refresh_WhenSessionExpired_Fails()
    {
        var (_, token, _) = await StartAsync();
        await NewDb().UserSessions.ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));

        Assert.False((await Sessions().RefreshAsync(token, Ip)).Success);
    }

    [Fact]
    public async Task Refresh_WhenUserBanned_RevokesSessionAndReturnsBanMessage()
    {
        var (user, token, session) = await StartAsync();
        var moderator = await AddUserAsync("mod", Role.ModeratorId);
        await AddSanctionAsync(user, moderator, SanctionKind.Ban, permanent: true);

        var result = await Sessions().RefreshAsync(token, Ip);

        Assert.False(result.Success);
        Assert.Equal("Konto zostało zablokowane na stałe.", result.Error);
        Assert.False(await IsActiveAsync(session));
    }

    [Fact]
    public async Task Refresh_WhenUserDeleted_RevokesSession()
    {
        var (_, token, session) = await StartAsync();
        await NewDb().Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.DeletedAt, DateTime.UtcNow));

        var result = await Sessions().RefreshAsync(token, Ip);

        Assert.False(result.Success);
        Assert.False(await IsActiveAsync(session));
    }

    // ===== kończenie sesji =====

    [Fact]
    public async Task End_ByRefreshToken_RevokesSessionAndLogsLogout()
    {
        var (user, token, session) = await StartAsync();

        await Sessions().EndAsync(token, jti: null, Ip);

        Assert.False(await IsActiveAsync(session));
        Assert.Contains(SecurityEventTypes.Logout, await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task End_ByJti_RevokesSession()
    {
        var (_, _, session) = await StartAsync();

        await Sessions().EndAsync(refreshToken: null, session.Jti, Ip);

        Assert.False(await IsActiveAsync(session));
    }

    [Fact]
    public async Task End_WithForgedSecret_DoesNotEndSomeoneElsesSession()
    {
        var (_, _, session) = await StartAsync();

        await Sessions().EndAsync($"{session.Id:N}.zgadywany-sekret", jti: null, Ip);

        Assert.True(await IsActiveAsync(session));
    }

    [Fact]
    public async Task End_CalledTwice_LogsLogoutOnce()
    {
        var (user, token, _) = await StartAsync();

        await Sessions().EndAsync(token, null, Ip);
        await Sessions().EndAsync(token, null, Ip);

        Assert.Single(await EventsOfAsync(user.Id), SecurityEventTypes.Logout);
    }

    [Fact]
    public async Task RevokeAll_KeepsExcludedSessionAndOtherUsersSessions()
    {
        var user = await AddUserAsync("marek");
        var other = await AddUserAsync("ania");
        for (var i = 0; i < 3; i++) await Sessions().StartAsync(user.Id, user.Username, "user", Ip);
        await Sessions().StartAsync(other.Id, other.Username, "user", Ip);
        var current = (await NewDb().UserSessions.FirstAsync(s => s.UserId == user.Id)).Jti;

        await Sessions().RevokeAllAsync(user.Id, exceptJti: current);

        var active = await NewDb().UserSessions.Where(s => s.RevokedAt == null).ToListAsync();
        Assert.Equal(2, active.Count);
        Assert.Contains(active, s => s.Jti == current);
        Assert.Contains(active, s => s.UserId == other.Id);
    }

    [Fact]
    public async Task RevokeAll_WithoutException_RevokesEverySessionOfUser()
    {
        var (user, _, session) = await StartAsync();

        await Sessions().RevokeAllAsync(user.Id);

        Assert.False(await IsActiveAsync(session));
    }

    // ===== aktywność sesji =====

    [Fact]
    public async Task IsActive_ReturnsFalse_ForUnknownOrExpiredSession()
    {
        var (_, _, session) = await StartAsync();
        Assert.True(await IsActiveAsync(session));
        Assert.False(await Sessions().IsActiveAsync("nieznane-jti", session.UserId, "user"));

        await NewDb().UserSessions.ExecuteUpdateAsync(s =>
            s.SetProperty(x => x.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));

        Assert.False(await IsActiveAsync(session));
    }

    // Podpis tokenu chroni tylko klucz. Gdyby wyciekł, sesja i tak nie przepuści tokenu z cudzym id albo inną rolą.
    [Fact]
    public async Task IsActive_ReturnsFalse_WhenTokenNamesOtherUserOrRole()
    {
        var (_, _, session) = await StartAsync();
        var other = await AddUserAsync("ktos_inny");

        Assert.False(await Sessions().IsActiveAsync(session.Jti, other.Id, "user"));
        Assert.False(await Sessions().IsActiveAsync(session.Jti, session.UserId, "admin"));
    }
}
