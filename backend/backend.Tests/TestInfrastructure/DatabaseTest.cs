using System.Security.Claims;
using backend.Data;
using backend.Entities;
using backend.Entities.Enums;
using backend.Options;
using backend.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace backend.Tests.TestInfrastructure;

// Baza dla testów korzystających z bazy danych. xUnit tworzy nowy obiekt klasy dla KAŻDEGO testu,
// więc każdy test dostaje własną, pustą bazę SQLite w pamięci – testy na siebie nie wpływają,
// a plik forum.db nie jest w ogóle dotykany.
public abstract class DatabaseTest : IDisposable
{
    public const string Password = "Haslo123";

    protected static readonly Microsoft.Extensions.Options.IOptions<backend.Options.LoginProtectionOptions> LoginProtection =
        Microsoft.Extensions.Options.Options.Create(new backend.Options.LoginProtectionOptions());
    public const string Ip = "127.0.0.1";

    // koszt 4 zamiast 12: w testach liczy się szybkość, a Verify i tak odczytuje koszt z hasha
    public static readonly string PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, 4);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly List<ForumDbContext> _contexts = [];

    protected FakeEmailSender Emails { get; } = new();

    protected DatabaseTest()
    {
        _connection.Open();   // baza w pamięci żyje tak długo, jak otwarte jest połączenie
        NewDb().Database.EnsureCreated();
    }

    // Nowy kontekst = "nowe żądanie HTTP". Stan sprawdzamy zawsze świeżym kontekstem,
    // żeby odczytać go z bazy, a nie z pamięci EF Core.
    protected ForumDbContext NewDb()
    {
        var db = new ForumDbContext(
            new DbContextOptionsBuilder<ForumDbContext>().UseSqlite(_connection).Options);
        _contexts.Add(db);
        return db;
    }

    public virtual void Dispose()
    {
        foreach (var db in _contexts) db.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }

    // ===== serwisy =====

    protected static IConfiguration Config { get; } = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "klucz-tylko-do-testow-o-dlugosci-co-najmniej-32-bajtow",
            ["Jwt:Issuer"] = "TestIssuer",
            ["Jwt:Audience"] = "TestAudience",
            ["Jwt:ExpiresMinutes"] = "15",
            ["Jwt:RefreshTokenDays"] = "7"
        })
        .Build();

    protected static TwoFactorOptions TwoFactorSettings { get; } = new()
    {
        CodeLifetimeMinutes = 10, MaxAttempts = 3, ResendCooldownSeconds = 60
    };

    protected SessionService Sessions(ForumDbContext? db = null) =>
        new(db ?? NewDb(), new TokenService(Config), Config);

    protected TwoFactorService TwoFactor(ForumDbContext? db = null) =>
        new(db ?? NewDb(), Emails, Microsoft.Extensions.Options.Options.Create(TwoFactorSettings),
            NullLogger<TwoFactorService>.Instance);

    protected AccountNotifier Notifier() => new(Emails, NullLogger<AccountNotifier>.Instance);

    // ===== kontrolery =====

    // Podstawia zalogowanego użytkownika (null = gość), tak jak zrobiłby to middleware JWT.
    protected static T SignIn<T>(T controller, User? user, string role = "user", string jti = "test-jti")
        where T : ControllerBase
    {
        var identity = user is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, role),
                new Claim(JwtRegisteredClaimNames.Jti, jti)
            ], "Test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    // ===== dane testowe =====

    protected async Task<User> AddUserAsync(string username = "wedkarz", Guid? roleId = null,
        bool twoFactor = false, DateTime? deletedAt = null)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            Email = $"{username.ToLowerInvariant()}@forum.test",
            PasswordHash = PasswordHash,
            RoleId = roleId ?? Role.UserId,
            TwoFactorEnabled = twoFactor,
            CreatedAt = DateTime.UtcNow.AddDays(-10),
            DeletedAt = deletedAt
        };
        await SaveAsync(user);
        return user;
    }

    protected async Task<Category> AddCategoryAsync(string name = "Spinning", int sortOrder = 0)
    {
        var category = new Category { Id = Guid.NewGuid(), Name = name, SortOrder = sortOrder };
        await SaveAsync(category);
        return category;
    }

    protected async Task<Post> AddPostAsync(User author, Category? category = null, string title = "Tytuł",
        string content = "Treść", DateTime? createdAt = null, DateTime? deletedAt = null,
        bool pinned = false, bool locked = false)
    {
        category ??= await AddCategoryAsync($"Kategoria {Guid.NewGuid():N}");
        var post = new Post
        {
            Id = Guid.NewGuid(), AuthorId = author.Id, CategoryId = category.Id, Title = title, Content = content,
            CreatedAt = createdAt ?? DateTime.UtcNow, DeletedAt = deletedAt, IsPinned = pinned, IsLocked = locked
        };
        await SaveAsync(post);
        return post;
    }

    protected async Task<Comment> AddCommentAsync(Post post, User author, string content = "Komentarz",
        DateTime? createdAt = null, DateTime? deletedAt = null)
    {
        var comment = new Comment
        {
            Id = Guid.NewGuid(), PostId = post.Id, AuthorId = author.Id, Content = content,
            CreatedAt = createdAt ?? DateTime.UtcNow, DeletedAt = deletedAt
        };
        await SaveAsync(comment);
        return comment;
    }

    protected Task RatePostAsync(Post post, User user, short value) => SaveAsync(new PostRating
    {
        PostId = post.Id, UserId = user.Id, Value = value, CreatedAt = DateTime.UtcNow
    });

    protected Task RateCommentAsync(Comment comment, User user, short value) => SaveAsync(new CommentRating
    {
        CommentId = comment.Id, UserId = user.Id, Value = value, CreatedAt = DateTime.UtcNow
    });

    protected async Task<SanctionType> AddSanctionTypeAsync(SanctionKind kind, int? defaultMinutes = 60)
    {
        var type = new SanctionType
        {
            Id = Guid.NewGuid(), Name = $"{kind} {Guid.NewGuid():N}", Kind = kind, DefaultDurationMinutes = defaultMinutes
        };
        await SaveAsync(type);
        return type;
    }

    // domyślnie: sankcja aktywna, trwająca od godziny do jutra
    protected async Task<UserSanction> AddSanctionAsync(User user, User issuedBy, SanctionKind kind,
        TimeSpan? startsIn = null, TimeSpan? expiresIn = null, bool permanent = false, bool revoked = false)
    {
        var now = DateTime.UtcNow;
        var sanction = new UserSanction
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            IssuedById = issuedBy.Id,
            SanctionTypeId = (await AddSanctionTypeAsync(kind)).Id,
            Reason = "Powód",
            StartsAt = now + (startsIn ?? TimeSpan.FromHours(-1)),
            ExpiresAt = permanent ? null : now + (expiresIn ?? TimeSpan.FromDays(1)),
            RevokedAt = revoked ? now : null
        };
        await SaveAsync(sanction);
        return sanction;
    }

    protected async Task SaveAsync(object entity)
    {
        var db = NewDb();
        db.Add(entity);
        await db.SaveChangesAsync();
    }

    protected Task<List<string>> EventsOfAsync(Guid? userId) =>
        NewDb().SecurityEvents.Where(e => e.UserId == userId).Select(e => e.EventType).ToListAsync();

    // cofa czas wysłania kodów, żeby w teście nie czekać 60 s na koniec cooldownu
    protected Task SkipCooldownAsync() =>
        NewDb().TwoFactorCodes.ExecuteUpdateAsync(s =>
            s.SetProperty(c => c.CreatedAt, c => c.CreatedAt.AddMinutes(-5)));
}
