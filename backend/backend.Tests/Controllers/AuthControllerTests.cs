using backend.Controllers;
using backend.Entities;
using backend.Services;
using backend.Tests.TestInfrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace backend.Tests.Controllers;

public class AuthControllerTests : DatabaseTest
{
    private class Environment(string name) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "backend";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private AuthController Controller(string? refreshCookie = null, string environment = "Development")
    {
        var db = NewDb();
        var sessions = Sessions(db);
        var controller = SignIn(new AuthController(new AuthService(db, sessions, TwoFactor(db), LoginProtection), sessions,
            new Environment(environment)), user: null);
        if (refreshCookie is not null)
            controller.Request.Headers.Cookie = $"forum_refresh={refreshCookie}";
        return controller;
    }

    private static string SetCookie(AuthController c) => c.Response.Headers.SetCookie.ToString();

    private async Task<string> RefreshTokenAsync()
    {
        var user = await AddUserAsync("marek");
        return (await Sessions().StartAsync(user.Id, user.Username, "user", Ip)).RefreshToken;
    }

    // Raport bezpieczeństwa F-03: poza Development ciasteczko ma Secure także wtedy, gdy żądanie przyszło po http
    [Theory]
    [InlineData("Development", false)]
    [InlineData("Production", true)]
    public async Task Login_RefreshCookieIsSecureOutsideDevelopment(string environment, bool secure)
    {
        await AddUserAsync("marek");
        var controller = Controller(environment: environment);

        await controller.Login(new() { Login = "marek", Password = Password });

        Assert.Equal(secure, SetCookie(controller).Contains("secure", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Login_PutsRefreshTokenOnlyInHttpOnlyCookie()
    {
        await AddUserAsync("marek");
        var controller = Controller();

        var result = await controller.Login(new() { Login = "marek", Password = Password });

        Assert.Equal(200, result.Status());
        Assert.NotEmpty(result.Text("accessToken"));
        Assert.False(result.Body().TryGetProperty("refreshToken", out _));

        var cookie = SetCookie(controller);
        Assert.StartsWith("forum_refresh=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401WithoutCookie()
    {
        await AddUserAsync("marek");
        var controller = Controller();

        Assert.Equal(401, (await controller.Login(new() { Login = "marek", Password = "ZleHaslo1" })).Status());
        Assert.Empty(SetCookie(controller));
    }

    [Fact]
    public async Task Login_WithTwoFactor_ReturnsChallenge_Then429_ThenSessionAfterCode()
    {
        var user = await AddUserAsync("marek", twoFactor: true);
        var first = Controller();

        var challenge = await first.Login(new() { Login = "marek", Password = Password });
        Assert.True(challenge.Body().GetProperty("requiresTwoFactor").GetBoolean());
        Assert.Empty(SetCookie(first));

        Assert.Equal(429, (await Controller().Login(new() { Login = "marek", Password = Password })).Status());

        var challengeId = Guid.Parse(challenge.Text("challengeId"));
        Assert.Equal(401, (await Controller()
            .LoginTwoFactor(new() { ChallengeId = challengeId, Code = Emails.WrongCodeFor(user.Email) })).Status());

        var last = Controller();
        Assert.Equal(200, (await last
            .LoginTwoFactor(new() { ChallengeId = challengeId, Code = Emails.LastCodeFor(user.Email) })).Status());
        Assert.StartsWith("forum_refresh=", SetCookie(last));
    }

    [Fact]
    public async Task Register_SignsUserIn_AndReturns409WhenNameIsTaken()
    {
        await AddUserAsync("marek");
        var controller = Controller();

        Assert.Equal(200, (await controller
            .Register(new() { Username = "nowy", Email = "nowy@forum.test", Password = Password })).Status());
        Assert.StartsWith("forum_refresh=", SetCookie(controller));
        Assert.Equal(409, (await Controller()
            .Register(new() { Username = "marek", Email = "x@forum.test", Password = Password })).Status());
    }

    [Fact]
    public async Task Refresh_WithoutCookie_Returns204() =>
        Assert.Equal(204, (await Controller().Refresh()).Status());

    [Fact]
    public async Task Refresh_WithValidCookie_ReplacesIt()
    {
        var token = await RefreshTokenAsync();
        var controller = Controller(token);

        Assert.Equal(200, (await controller.Refresh()).Status());
        Assert.StartsWith("forum_refresh=", SetCookie(controller));
        Assert.DoesNotContain(token, SetCookie(controller));
    }

    [Fact]
    public async Task Refresh_WithInvalidCookie_Returns401AndDeletesIt()
    {
        var controller = Controller("nieprawidlowy");

        Assert.Equal(401, (await controller.Refresh()).Status());
        Assert.Contains("expires=Thu, 01 Jan 1970", SetCookie(controller));
    }

    [Fact]
    public async Task Logout_EndsSessionAndDeletesCookie()
    {
        var token = await RefreshTokenAsync();
        var controller = Controller(token);

        Assert.Equal(204, (await controller.Logout()).Status());

        Assert.Contains("expires=Thu, 01 Jan 1970", SetCookie(controller));
        Assert.Equal(401, (await Controller(token).Refresh()).Status());
    }
}
