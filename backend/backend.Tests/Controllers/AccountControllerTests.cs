using backend.Controllers;
using backend.DTOs.Account;
using backend.Entities;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Controllers;

public class AccountControllerTests : DatabaseTest
{
    private const string NewPassword = "NoweHaslo1";
    private const string NewEmail = "nowy@forum.test";

    private AccountController Controller(User? user, string jti = "test-jti")
    {
        var db = NewDb();
        return SignIn(new AccountController(db, TwoFactor(db), Notifier(), Sessions(db)), user, jti: jti);
    }

    private static ChangePasswordRequest PasswordChange(string? code = null, string current = Password,
        string next = NewPassword) => new() { CurrentPassword = current, NewPassword = next, Code = code };

    private static ChangeEmailRequest EmailChange(string? newCode = null, string? currentCode = null,
        string email = NewEmail, string password = Password) =>
        new() { NewEmail = email, Password = password, NewEmailCode = newCode, CurrentEmailCode = currentCode };

    private async Task<bool> PasswordIsAsync(string password) =>
        BCrypt.Net.BCrypt.Verify(password, (await NewDb().Users.FirstAsync()).PasswordHash);

    private async Task<string> EmailAsync(User user) =>
        (await NewDb().Users.SingleAsync(u => u.Id == user.Id)).Email;

    [Fact]
    public async Task Get_ReturnsAccountInfo_Or401ForDeletedUser()
    {
        var user = await AddUserAsync("marek", twoFactor: true);
        var deleted = await AddUserAsync("usuniety", deletedAt: DateTime.UtcNow);

        var result = await Controller(user).Get();

        Assert.Equal("marek@forum.test", result.Text("email"));
        Assert.True(result.Body().GetProperty("twoFactorEnabled").GetBoolean());
        Assert.Equal(401, (await Controller(deleted).Get()).Status());
        Assert.Equal(401, (await Controller(null).Get()).Status());
    }

    // ===== zmiana hasła =====

    [Fact]
    public async Task ChangePassword_SavesItAndSignsOutOtherDevicesOnly()
    {
        var user = await AddUserAsync();
        await Sessions().StartAsync(user.Id, user.Username, "user", Ip);
        var current = (await NewDb().UserSessions.SingleAsync()).Jti;
        await Sessions().StartAsync(user.Id, user.Username, "user", Ip);

        var result = await Controller(user, current).ChangePassword(PasswordChange());

        Assert.Equal(200, result.Status());
        Assert.True(await PasswordIsAsync(NewPassword));
        Assert.Equal(current, (await NewDb().UserSessions.SingleAsync(s => s.RevokedAt == null)).Jti);
        Assert.Contains(SecurityEventTypes.PasswordChanged, await EventsOfAsync(user.Id));
        Assert.Contains("zmieniono hasło", Assert.Single(Emails.Sent).Subject);
    }

    [Theory]
    [InlineData("ZleHaslo1", NewPassword, "Obecne hasło jest nieprawidłowe.")]
    [InlineData(Password, Password, "Nowe hasło musi różnić się od obecnego.")]
    public async Task ChangePassword_WithWrongOrSamePassword_Returns400(string current, string next, string error)
    {
        var user = await AddUserAsync();

        var result = await Controller(user).ChangePassword(PasswordChange(current: current, next: next));

        Assert.Equal(400, result.Status());
        Assert.Equal(error, result.Text("error"));
        Assert.True(await PasswordIsAsync(Password));
    }

    [Fact]
    public async Task ChangePassword_WithTwoFactor_RequiresCodeFromEmail()
    {
        var user = await AddUserAsync(twoFactor: true);

        var codeSent = await Controller(user).ChangePassword(PasswordChange());
        Assert.Equal(202, codeSent.Status());
        Assert.True(codeSent.Body().GetProperty("requiresCode").GetBoolean());

        var code = Emails.LastCodeFor(user.Email);
        Assert.Equal(400, (await Controller(user)
            .ChangePassword(PasswordChange(Emails.WrongCodeFor(user.Email)))).Status());
        Assert.True(await PasswordIsAsync(Password));   // wciąż stare

        Assert.Equal(200, (await Controller(user).ChangePassword(PasswordChange(code))).Status());
        Assert.True(await PasswordIsAsync(NewPassword));
    }

    [Fact]
    public async Task ChangePassword_WithTwoFactor_ResendingTooSoon_Returns429()
    {
        var user = await AddUserAsync(twoFactor: true);
        await Controller(user).ChangePassword(PasswordChange());

        var result = await Controller(user).ChangePassword(PasswordChange());

        Assert.Equal(429, result.Status());
        Assert.InRange(result.Body().GetProperty("retryAfterSeconds").GetInt32(), 1, 60);
    }

    // ===== zmiana e-maila =====

    [Fact]
    public async Task ChangeEmail_WithoutTwoFactor_NeedsOnlyCodeFromNewAddress()
    {
        var user = await AddUserAsync("marek");

        var codeSent = await Controller(user).ChangeEmail(EmailChange(email: "  Nowy@Forum.Test "));
        Assert.Equal(202, codeSent.Status());
        Assert.False(codeSent.Body().GetProperty("requiresCurrentEmailCode").GetBoolean());
        Assert.Equal(NewEmail, Assert.Single(Emails.Sent).To);
        Assert.Equal("marek@forum.test", await EmailAsync(user));   // jeszcze nie zmieniony

        var result = await Controller(user).ChangeEmail(EmailChange(Emails.LastCodeFor(NewEmail)));

        Assert.Equal(200, result.Status());
        Assert.Equal(NewEmail, await EmailAsync(user));
        Assert.Contains(SecurityEventTypes.EmailChanged, await EventsOfAsync(user.Id));
        Assert.Contains(Emails.Sent, m => m.To == "marek@forum.test" && m.Subject.Contains("zmieniono adres"));
    }

    [Fact]
    public async Task ChangeEmail_WithTwoFactor_NeedsCodesFromBothAddresses()
    {
        var user = await AddUserAsync("marek", twoFactor: true);
        var codeSent = await Controller(user).ChangeEmail(EmailChange());
        Assert.True(codeSent.Body().GetProperty("requiresCurrentEmailCode").GetBoolean());
        var (newCode, currentCode) = (Emails.LastCodeFor(NewEmail), Emails.LastCodeFor(user.Email));

        // pomyłka w jednym kodzie nie zużywa drugiego
        var wrong = await Controller(user).ChangeEmail(EmailChange(Emails.WrongCodeFor(NewEmail), currentCode));
        Assert.Equal(400, wrong.Status());
        Assert.StartsWith("Kod z nowego adresu", wrong.Text("error"));

        Assert.Equal(200, (await Controller(user).ChangeEmail(EmailChange(newCode, currentCode))).Status());
        Assert.Equal(NewEmail, await EmailAsync(user));
    }

    [Fact]
    public async Task ChangeEmail_CodeForOneAddressDoesNotConfirmAnother()
    {
        var user = await AddUserAsync("marek");
        await Controller(user).ChangeEmail(EmailChange());

        var result = await Controller(user)
            .ChangeEmail(EmailChange(Emails.LastCodeFor(NewEmail), email: "inny@forum.test"));

        Assert.Equal(400, result.Status());
        Assert.Equal("marek@forum.test", await EmailAsync(user));
    }

    [Fact]
    public async Task ChangeEmail_WithWrongPasswordSameOrTakenAddress_SendsNothing()
    {
        var user = await AddUserAsync("marek");
        await AddUserAsync("ania");

        Assert.Equal(400, (await Controller(user).ChangeEmail(EmailChange(password: "ZleHaslo1"))).Status());
        Assert.Equal(400, (await Controller(user).ChangeEmail(EmailChange(email: "MAREK@forum.test"))).Status());
        Assert.Equal(409, (await Controller(user).ChangeEmail(EmailChange(email: "ANIA@forum.test"))).Status());
        Assert.Empty(Emails.Sent);
    }
}
