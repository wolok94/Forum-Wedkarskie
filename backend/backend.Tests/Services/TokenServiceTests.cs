using System.Security.Claims;
using System.Text;
using backend.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace backend.Tests.Services;

public class TokenServiceTests
{
    private const string Key = "klucz-tylko-do-testow-o-dlugosci-co-najmniej-32-bajtow";

    private static IConfiguration Config(string? expiresMinutes = "30") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Key, ["Jwt:Issuer"] = "Issuer", ["Jwt:Audience"] = "Audience",
            ["Jwt:ExpiresMinutes"] = expiresMinutes
        }).Build();

    private static Task<TokenValidationResult> ValidateAsync(string token, string key = Key) =>
        new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "Issuer",
            ValidAudience = "Audience",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
        });

    [Fact]
    public async Task CreateToken_ContainsUserDataAndSessionId()
    {
        var userId = Guid.NewGuid();

        var (token, _) = new TokenService(Config()).CreateToken(userId, "marek", "moderator", "jti-1");

        var result = await ValidateAsync(token);
        Assert.True(result.IsValid);
        Assert.Equal(userId.ToString(), result.ClaimsIdentity.FindFirst(ClaimTypes.NameIdentifier)?.Value);
        Assert.Equal("marek", result.ClaimsIdentity.FindFirst(ClaimTypes.Name)?.Value);
        Assert.Equal("moderator", result.ClaimsIdentity.FindFirst(ClaimTypes.Role)?.Value);
        Assert.Equal("jti-1", result.ClaimsIdentity.FindFirst(JwtRegisteredClaimNames.Jti)?.Value);
    }

    [Fact]
    public async Task CreateToken_IsRejected_WhenVerifiedWithDifferentKey()
    {
        var (token, _) = new TokenService(Config()).CreateToken(Guid.NewGuid(), "marek", "user", "jti-1");

        var result = await ValidateAsync(token, key: "zupelnie-inny-klucz-ktory-tez-ma-ponad-32-bajty");

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("30", 30)]
    [InlineData(null, 15)]   // brak ustawienia -> domyślne 15 minut
    public void CreateToken_ExpiresAfterConfiguredTime(string? configured, int expectedMinutes)
    {
        var (token, expiresAt) = new TokenService(Config(configured)).CreateToken(Guid.NewGuid(), "marek", "user", "j");

        Assert.Equal(DateTime.UtcNow.AddMinutes(expectedMinutes), expiresAt, TimeSpan.FromSeconds(5));
        Assert.Equal(expiresAt, new JsonWebToken(token).ValidTo, TimeSpan.FromSeconds(1));
    }
}
