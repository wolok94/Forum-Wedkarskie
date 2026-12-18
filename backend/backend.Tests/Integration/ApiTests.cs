using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using backend.DTOs.Auth;
using backend.Entities;
using backend.Entities.Enums;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Integration;

// Całe żądania HTTP przez prawdziwy pipeline. Sprawdzamy to, czego nie widać przy bezpośrednim wywołaniu
// kontrolera: [Authorize], role, unieważnianie tokenów, ciasteczka, walidację i format JSON.
public class ApiTests(ForumApiFactory api) : IClassFixture<ForumApiFactory>
{
    private static readonly Guid AnyId = Guid.NewGuid();

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url) =>
        client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url)
        {
            Content = method is "GET" or "DELETE" ? null : JsonContent.Create(new { })
        });

    // ===== kto ma dostęp =====

    [Theory]
    [InlineData("/api/posts")]
    [InlineData("/api/posts/categories")]
    public async Task PublicEndpoints_WorkWithoutLogin(string url) =>
        Assert.Equal(HttpStatusCode.OK, (await api.CreateClient().GetAsync(url)).StatusCode);

    [Theory]
    [InlineData("POST", "/api/posts")]
    [InlineData("POST", "/api/posts/{id}/comments")]
    [InlineData("PUT", "/api/posts/{id}/vote")]
    [InlineData("DELETE", "/api/comments/{id}/vote")]
    [InlineData("POST", "/api/reports")]
    [InlineData("GET", "/api/profile")]
    [InlineData("GET", "/api/profile/posts")]
    [InlineData("GET", "/api/account")]
    [InlineData("POST", "/api/account/password")]
    [InlineData("POST", "/api/account/email")]
    [InlineData("POST", "/api/account/2fa/disable")]
    [InlineData("GET", "/api/moderation/users")]
    [InlineData("GET", "/api/reports")]
    public async Task ProtectedEndpoints_Return401WithoutLogin(string method, string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(api.CreateClient(), method, url.Replace("{id}", AnyId.ToString()))).StatusCode);

    public static TheoryData<string, string> ModeratorEndpoints => new()
    {
        { "GET", "/api/moderation/users" },
        { "GET", "/api/moderation/sanction-types" },
        { "GET", $"/api/moderation/users/{AnyId}/sanctions" },
        { "POST", $"/api/moderation/users/{AnyId}/sanctions" },
        { "DELETE", $"/api/moderation/sanctions/{AnyId}" },
        { "GET", "/api/reports" },
        { "PATCH", $"/api/reports/{AnyId}/status" },
        { "PATCH", $"/api/reports/{AnyId}/remove-content" }
    };

    [Theory]
    [MemberData(nameof(ModeratorEndpoints))]
    public async Task ModeratorEndpoints_AreForbiddenForUsers_AllowedForModeratorsAndAdmins(string method, string url)
    {
        var (user, _) = await api.SignedInClientAsync(Role.UserId);
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(user, method, url)).StatusCode);

        foreach (var role in new[] { Role.ModeratorId, Role.AdminId })
        {
            var (client, _) = await api.SignedInClientAsync(role);
            var status = (await SendAsync(client, method, url)).StatusCode;
            Assert.NotEqual(HttpStatusCode.Forbidden, status);
            Assert.NotEqual(HttpStatusCode.Unauthorized, status);
        }
    }

    // ===== sesja =====

    [Fact]
    public async Task ForgedToken_IsRejected()
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "to.nie.token");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/profile")).StatusCode);
    }

    [Fact]
    public async Task Logout_InvalidatesAccessTokenImmediately()
    {
        var (client, _) = await api.SignedInClientAsync(Role.UserId);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/profile")).StatusCode);

        await client.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/profile")).StatusCode);
    }

    [Fact]
    public async Task Ban_InvalidatesAccessTokenImmediatelyAndBlocksLogin()
    {
        var (victim, user) = await api.SignedInClientAsync(Role.UserId);
        var (moderator, _) = await api.SignedInClientAsync(Role.ModeratorId);
        var typeId = await api.WithDbAsync(async db =>
        {
            var type = new SanctionType { Id = Guid.NewGuid(), Name = "Ban testowy", Kind = SanctionKind.Ban };
            db.SanctionTypes.Add(type);
            await db.SaveChangesAsync();
            return type.Id;
        });

        var ban = await moderator.PostAsJsonAsync($"/api/moderation/users/{user.Id}/sanctions",
            new { sanctionTypeId = typeId, reason = "Spam" });
        Assert.Equal(HttpStatusCode.OK, ban.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await victim.GetAsync("/api/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { login = user.Username, password = DatabaseTest.Password })).StatusCode);
    }

    [Fact]
    public async Task RefreshCookie_RestoresSessionAfterPageReload()
    {
        // klient testowy przechowuje ciasteczka tak jak przeglądarka
        var (client, user) = await api.SignedInClientAsync(Role.UserId);
        client.DefaultRequestHeaders.Authorization = null;   // F5: token z pamięci znika, ciasteczko zostaje

        var response = await client.PostAsync("/api/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(user.Id, (await response.Content.ReadFromJsonAsync<AuthResponse>())!.UserId);
    }

    // ===== walidacja i format danych =====

    [Fact]
    public async Task Register_WithInvalidData_Returns400WithErrorsForEachField()
    {
        var response = await api.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { username = "a", email = "zly", password = "krotkie" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Username", out _));
        Assert.True(errors.TryGetProperty("Email", out _));
        Assert.True(errors.TryGetProperty("Password", out _));
    }

    [Fact]
    public async Task WholeFlow_PostReportAndRemoval()
    {
        var (author, _) = await api.SignedInClientAsync(Role.UserId);
        var (reader, _) = await api.SignedInClientAsync(Role.UserId);
        var (moderator, _) = await api.SignedInClientAsync(Role.ModeratorId);
        var categoryId = await api.WithDbAsync(async db =>
        {
            var category = new Category { Id = Guid.NewGuid(), Name = "Kategoria testowa" };
            db.Categories.Add(category);
            await db.SaveChangesAsync();
            return category.Id;
        });

        // autor pisze post, czytelnik go zgłasza
        var created = await author.PostAsJsonAsync("/api/posts", new { title = "Tani sprzęt", content = "Kup", categoryId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var postId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        // powody i statusy muszą być w JSON tekstem ("Spam"), bo tak czyta je frontend
        var reported = await reader.PostAsJsonAsync("/api/reports", new { postId, reason = "Spam" });
        var report = await reported.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Spam", report.GetProperty("reason").GetString());
        Assert.Equal("Pending", report.GetProperty("status").GetString());

        // moderator usuwa treść – post znika z forum
        var removed = await moderator.PatchAsync($"/api/reports/{report.GetProperty("id").GetGuid()}/remove-content", null);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"/api/posts/{postId}")).StatusCode);
    }

    [Fact]
    public async Task Migrations_CreateWorkingDatabase() =>
        Assert.Empty(await api.WithDbAsync(async db => await db.Database.GetPendingMigrationsAsync()));
}
