using System.Net.Http.Headers;
using System.Net.Http.Json;
using backend.Data;
using backend.DTOs.Auth;
using backend.Entities;
using backend.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace backend.Tests.TestInfrastructure;

// Uruchamia cały backend (Program.cs) w pamięci, z bazą SQLite w pamięci i atrapą poczty.
// Potrzebne tam, gdzie liczy się pipeline HTTP: JWT, role, ciasteczka, walidacja modeli, migracje.
public class ForumApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    // W repozytorium nie ma już klucza JWT, a poza Development backend bez niego nie wystartuje.
    public const string JwtKey = "klucz-tylko-do-testow-api-o-dlugosci-co-najmniej-32-bajtow";

    public FakeEmailSender Emails { get; } = new();

    // Poza Development ciasteczko sesji ma Secure, więc po zwykłym http klient by go nie odesłał – jak przeglądarka.
    public ForumApiFactory() => ClientOptions.BaseAddress = new Uri("https://localhost");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseEnvironment("Testing");   // inne niż Development -> bez danych przykładowych z DatabaseSeeder
        builder.UseSetting("Jwt:Key", JwtKey);
        // wszystkie testy API idą z jednego adresu IP – limity sprawdza osobny test z niskimi wartościami
        builder.UseSetting("RateLimits:AuthPerMinute", "100000");
        builder.UseSetting("RateLimits:PasswordChecksPer15Minutes", "100000");
        builder.UseSetting("RateLimits:WritesPerMinute", "100000");
        builder.UseSetting("LoginProtection:MaxFailedAttempts", "100000");   // blokadę adresu sprawdza AuthServiceTests

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ForumDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ForumDbContext>>();
            services.AddDbContext<ForumDbContext>(o => o.UseSqlite(_connection));

            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
        });
    }

    public async Task<T> WithDbAsync<T>(Func<ForumDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ForumDbContext>());
    }

    public Task<User> AddUserAsync(string username, Guid roleId, bool twoFactor = false) => WithDbAsync(async db =>
    {
        var user = new User
        {
            Id = Guid.NewGuid(), Username = username, Email = $"{username}@forum.test",
            PasswordHash = DatabaseTest.PasswordHash, RoleId = roleId, TwoFactorEnabled = twoFactor,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    });

    // klient z tokenem użytkownika o podanej roli
    public async Task<(HttpClient Client, User User)> SignedInClientAsync(Guid roleId)
    {
        var user = await AddUserAsync($"u{Guid.NewGuid():N}"[..20], roleId);
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { login = user.Username, password = DatabaseTest.Password });
        response.EnsureSuccessStatusCode();

        var session = await response.Content.ReadFromJsonAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session!.AccessToken);
        return (client, user);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
