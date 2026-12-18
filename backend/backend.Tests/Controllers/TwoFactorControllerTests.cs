using backend.Controllers;
using backend.Entities;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Controllers;

public class TwoFactorControllerTests : DatabaseTest
{
    private TwoFactorController Controller(User? user)
    {
        var db = NewDb();
        return SignIn(new TwoFactorController(db, TwoFactor(db), Notifier()), user);
    }

    private async Task<bool> IsEnabledAsync() => (await NewDb().Users.SingleAsync()).TwoFactorEnabled;

    [Fact]
    public async Task Setup_EnablesTwoFactorOnlyAfterConfirmingCode()
    {
        var user = await AddUserAsync();

        Assert.Equal(202, (await Controller(user).StartSetup()).Status());
        Assert.False(await IsEnabledAsync());

        Assert.Equal(400, (await Controller(user)
            .ConfirmSetup(new() { Code = Emails.WrongCodeFor(user.Email) })).Status());
        Assert.False(await IsEnabledAsync());

        var code = Emails.LastCodeFor(user.Email);
        Assert.Equal(200, (await Controller(user).ConfirmSetup(new() { Code = code })).Status());
        Assert.True(await IsEnabledAsync());
        Assert.Contains(SecurityEventTypes.TwoFactorEnabled, await EventsOfAsync(user.Id));
        Assert.Contains("włączono", Emails.Sent[^1].Subject);
    }

    [Fact]
    public async Task Setup_WhenAlreadyEnabled_Returns400()
    {
        var user = await AddUserAsync(twoFactor: true);

        Assert.Equal(400, (await Controller(user).StartSetup()).Status());
        Assert.Equal(400, (await Controller(user).ConfirmSetup(new() { Code = "123456" })).Status());
        Assert.Empty(Emails.Sent);
    }

    [Fact]
    public async Task Disable_RequiresPasswordAndCode()
    {
        var user = await AddUserAsync(twoFactor: true);

        Assert.Equal(400, (await Controller(user).Disable(new() { Password = "ZleHaslo1" })).Status());
        Assert.Empty(Emails.Sent);   // bez hasła nie da się spamować mailami

        Assert.Equal(202, (await Controller(user).Disable(new() { Password = Password })).Status());
        Assert.True(await IsEnabledAsync());

        var code = Emails.LastCodeFor(user.Email);
        Assert.Equal(200, (await Controller(user).Disable(new() { Password = Password, Code = code })).Status());
        Assert.False(await IsEnabledAsync());
        Assert.Contains(SecurityEventTypes.TwoFactorDisabled, await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task Disable_WhenAlreadyDisabled_Returns400() =>
        Assert.Equal(400, (await Controller(await AddUserAsync()).Disable(new() { Password = Password })).Status());

    [Fact]
    public async Task AllActions_ForGuest_Return401()
    {
        Assert.Equal(401, (await Controller(null).StartSetup()).Status());
        Assert.Equal(401, (await Controller(null).ConfirmSetup(new() { Code = "123456" })).Status());
        Assert.Equal(401, (await Controller(null).Disable(new() { Password = Password })).Status());
    }
}
