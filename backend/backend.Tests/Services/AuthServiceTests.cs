using backend.DTOs.Auth;
using backend.DTOs.TwoFactor;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Services;

public class AuthServiceTests : DatabaseTest
{
    private AuthService Auth()
    {
        var db = NewDb();
        return new AuthService(db, Sessions(db), TwoFactor(db), LoginProtection);
    }

    private static RegisterRequest NewAccount(string username = "nowy", string email = "nowy@forum.test") =>
        new() { Username = username, Email = email, Password = Password };

    private static LoginRequest Credentials(string login, string password = Password) =>
        new() { Login = login, Password = password };

    // ===== rejestracja =====

    [Fact]
    public async Task Register_CreatesUserWithUserRoleAndStartsSession()
    {
        var result = await Auth().RegisterAsync(NewAccount(" nowy ", "  Nowy@Forum.TEST "), Ip);

        Assert.True(result.Success);
        Assert.Equal("user", result.Session!.Response.Role);

        var user = await NewDb().Users.SingleAsync();
        Assert.Equal("nowy", user.Username);
        Assert.Equal("nowy@forum.test", user.Email);
        Assert.Equal(Role.UserId, user.RoleId);
        Assert.Equal(1, await NewDb().UserSessions.CountAsync());
    }

    [Fact]
    public async Task Register_StoresPasswordAsBcryptHash()
    {
        await Auth().RegisterAsync(NewAccount(), Ip);

        var hash = (await NewDb().Users.SingleAsync()).PasswordHash;
        Assert.NotEqual(Password, hash);
        Assert.True(BCrypt.Net.BCrypt.Verify(Password, hash));
    }

    [Theory]
    [InlineData("inny", "MAREK@forum.test", "Konto z tym adresem e-mail już istnieje.")]
    [InlineData("MAREK", "inny@forum.test", "Ta nazwa użytkownika jest zajęta.")]
    public async Task Register_WhenEmailOrUsernameTaken_FailsRegardlessOfCase(string username, string email, string error)
    {
        await AddUserAsync("marek");

        var result = await Auth().RegisterAsync(NewAccount(username, email), Ip);

        Assert.False(result.Success);
        Assert.Equal(error, result.Error);
        Assert.Equal(1, await NewDb().Users.CountAsync());
    }

    // ===== logowanie =====

    [Theory]
    [InlineData("marek")]
    [InlineData("  MAREK ")]
    [InlineData("marek@forum.test")]
    [InlineData("Marek@Forum.Test")]
    public async Task Login_AcceptsUsernameOrEmail_IgnoringCaseAndSpaces(string login)
    {
        var user = await AddUserAsync("marek");

        var result = await Auth().LoginAsync(Credentials(login), Ip);

        Assert.True(result.Success);
        Assert.Equal(user.Id, result.Session!.Response.UserId);
        Assert.Null(result.Challenge);
    }

    [Fact]
    public async Task Login_ReturnsRoleOfUser()
    {
        await AddUserAsync("mod", Role.ModeratorId);

        var result = await Auth().LoginAsync(Credentials("mod"), Ip);

        Assert.Equal("moderator", result.Session!.Response.Role);
    }

    [Fact]
    public async Task Login_AfterFiveWrongPasswords_RejectsEvenCorrectPassword()
    {
        await AddUserAsync("marek");

        // nick i e-mail to to samo konto – liczą się razem
        for (var i = 0; i < 5; i++)
            await Auth().LoginAsync(Credentials(i % 2 == 0 ? "marek" : "marek@forum.test", "ZleHaslo1"), Ip);

        var locked = await Auth().LoginAsync(Credentials("marek"), Ip);

        Assert.False(locked.Success);
        Assert.InRange(locked.RetryAfterSeconds!.Value, 14 * 60, 15 * 60);
        Assert.Equal(0, await NewDb().UserSessions.CountAsync());
    }

    [Fact]
    public async Task Login_Lockout_EndsAfterLockoutTime()
    {
        await AddUserAsync("marek");
        for (var i = 0; i < 5; i++)
            await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);

        await NewDb().SecurityEvents.ExecuteUpdateAsync(s =>
            s.SetProperty(e => e.CreatedAt, e => e.CreatedAt.AddMinutes(-16)));

        Assert.True((await Auth().LoginAsync(Credentials("marek"), Ip)).Success);
    }

    [Fact]
    public async Task Login_SuccessfulLogin_ResetsFailedAttempts()
    {
        await AddUserAsync("marek");
        for (var i = 0; i < 4; i++)
            await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);
        Assert.True((await Auth().LoginAsync(Credentials("marek"), Ip)).Success);

        for (var i = 0; i < 4; i++)
            await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);

        Assert.True((await Auth().LoginAsync(Credentials("marek"), Ip)).Success);
    }

    [Fact]
    public async Task Login_Lockout_LooksTheSameForUnknownLogin()
    {
        await AddUserAsync("marek");
        for (var i = 0; i < 5; i++)
        {
            await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);
            await Auth().LoginAsync(Credentials("nikt", "ZleHaslo1"), Ip);
        }

        var existing = await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);
        var unknown = await Auth().LoginAsync(Credentials("nikt", "ZleHaslo1"), Ip);

        Assert.Equal(existing.Error, unknown.Error);
        Assert.NotNull(unknown.RetryAfterSeconds);
    }

    [Fact]
    public async Task Login_WithWrongPasswordOrUnknownUser_ReturnsTheSameError()
    {
        // ten sam komunikat – atakujący nie dowie się, czy konto istnieje
        var user = await AddUserAsync("marek");

        var wrongPassword = await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);
        var unknownUser = await Auth().LoginAsync(Credentials("nikt"), Ip);

        Assert.False(wrongPassword.Success);
        Assert.False(unknownUser.Success);
        Assert.Equal(wrongPassword.Error, unknownUser.Error);
        Assert.Equal([SecurityEventTypes.LoginFailed], await EventsOfAsync(user.Id));
        Assert.Equal([SecurityEventTypes.LoginFailed], await EventsOfAsync(null));
        Assert.Equal(0, await NewDb().UserSessions.CountAsync());
    }

    [Fact]
    public async Task Login_WithVeryLongLogin_LogsTruncatedIdentifier()
    {
        await Auth().LoginAsync(Credentials(new string('a', 400)), Ip);

        Assert.Equal(255, (await NewDb().SecurityEvents.SingleAsync()).Identifier!.Length);
    }

    [Fact]
    public async Task Login_ToDeletedAccount_Fails()
    {
        await AddUserAsync("marek", deletedAt: DateTime.UtcNow);

        Assert.False((await Auth().LoginAsync(Credentials("marek"), Ip)).Success);
    }

    [Fact]
    public async Task Login_WhenBanned_FailsWithBanMessage()
    {
        var user = await AddUserAsync("marek");
        await AddSanctionAsync(user, await AddUserAsync("mod", Role.ModeratorId), SanctionKind.Ban, permanent: true);

        var result = await Auth().LoginAsync(Credentials("marek"), Ip);

        Assert.False(result.Success);
        Assert.Equal("Konto zostało zablokowane na stałe.", result.Error);
    }

    [Fact]
    public async Task Login_WhenOnlyMuted_Succeeds()
    {
        var user = await AddUserAsync("marek");
        await AddSanctionAsync(user, await AddUserAsync("mod", Role.ModeratorId), SanctionKind.Mute);

        Assert.True((await Auth().LoginAsync(Credentials("marek"), Ip)).Success);
    }

    // ===== logowanie z 2FA =====

    [Fact]
    public async Task Login_WithTwoFactor_SendsCodeInsteadOfStartingSession()
    {
        var user = await AddUserAsync("marek", twoFactor: true);

        var result = await Auth().LoginAsync(Credentials("marek"), Ip);

        Assert.True(result.Success);
        Assert.Null(result.Session);
        Assert.Equal("ma***@forum.test", result.Challenge!.MaskedEmail);
        Assert.Equal(user.Email, Assert.Single(Emails.Sent).To);
        Assert.Equal(0, await NewDb().UserSessions.CountAsync());
    }

    [Fact]
    public async Task Login_WithTwoFactor_WrongPassword_DoesNotSendCode()
    {
        await AddUserAsync("marek", twoFactor: true);

        await Auth().LoginAsync(Credentials("marek", "ZleHaslo1"), Ip);

        Assert.Empty(Emails.Sent);
    }

    [Fact]
    public async Task Login_WithTwoFactor_AskingForCodeTooSoon_ReturnsRetryAfter()
    {
        await AddUserAsync("marek", twoFactor: true);
        await Auth().LoginAsync(Credentials("marek"), Ip);

        var second = await Auth().LoginAsync(Credentials("marek"), Ip);

        Assert.False(second.Success);
        Assert.InRange(second.RetryAfterSeconds!.Value, 1, 60);
    }

    private async Task<(User User, TwoFactorLoginRequest Request)> PassFirstStepAsync()
    {
        var user = await AddUserAsync("marek", twoFactor: true);
        var challenge = (await Auth().LoginAsync(Credentials("marek"), Ip)).Challenge!;
        return (user, new TwoFactorLoginRequest
        {
            ChallengeId = challenge.ChallengeId, Code = Emails.LastCodeFor(user.Email)
        });
    }

    [Fact]
    public async Task CompleteTwoFactorLogin_WithCorrectCode_StartsSession()
    {
        var (user, request) = await PassFirstStepAsync();

        var result = await Auth().CompleteTwoFactorLoginAsync(request, Ip);

        Assert.True(result.Success);
        Assert.Equal(user.Id, result.Session!.Response.UserId);
    }

    [Fact]
    public async Task CompleteTwoFactorLogin_WithWrongCode_Fails()
    {
        var (user, request) = await PassFirstStepAsync();
        request.Code = Emails.WrongCodeFor(user.Email);

        var result = await Auth().CompleteTwoFactorLoginAsync(request, Ip);

        Assert.False(result.Success);
        Assert.Equal(0, await NewDb().UserSessions.CountAsync());
    }

    [Fact]
    public async Task CompleteTwoFactorLogin_WhenBannedAfterCodeWasSent_Fails()
    {
        var (user, request) = await PassFirstStepAsync();
        await AddSanctionAsync(user, await AddUserAsync("mod", Role.ModeratorId), SanctionKind.Ban, permanent: true);

        var result = await Auth().CompleteTwoFactorLoginAsync(request, Ip);

        Assert.False(result.Success);
        Assert.Equal("Konto zostało zablokowane na stałe.", result.Error);
    }
}
