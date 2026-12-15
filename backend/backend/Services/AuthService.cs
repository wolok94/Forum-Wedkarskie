    using backend.Authorization;
    using backend.Data;
    using backend.DTOs.Auth;
    using backend.Entities;
    using backend.Services.Interfaces;
    using global::backend.Authorization;
    using global::backend.Data;
    using global::backend.Entities;
    using global::backend.Services.Interfaces;
    using Microsoft.EntityFrameworkCore;
using backend.Entities.Enums;

    namespace backend.Services;

    public class AuthService(ForumDbContext db, ITokenService tokens) : IAuthService
    {
        private const int BcryptWorkFactor = 12;   // tak samo jak hashe w seederze ($2b$12$...)

        // sprawdzamy go, gdy użytkownik nie istnieje – czas odpowiedzi nie zdradza, czy login jest w bazie
        private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("dummy-password", BcryptWorkFactor);

        public async Task<AuthResult> RegisterAsync(RegisterRequest request)
        {
            var username = request.Username.Trim();
            var email = request.Email.Trim().ToLowerInvariant();

            if (await db.Users.AnyAsync(u => u.Email.ToLower() == email))
                return new AuthResult(false, Error: "Konto z tym adresem e-mail już istnieje.");

            if (await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower()))
                return new AuthResult(false, Error: "Ta nazwa użytkownika jest zajęta.");

            var user = new User
            {
                Id = Guid.NewGuid(),
                Username = username,
                Email = email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, BcryptWorkFactor),
                RoleId = Role.UserId,           // nowy użytkownik ZAWSZE dostaje rolę user
                CreatedAt = DateTime.UtcNow
            };

            db.Users.Add(user);

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // dwie rejestracje w tej samej chwili – złapie to unikalny indeks w bazie
                return new AuthResult(false, Error: "Nazwa użytkownika lub e-mail są już zajęte.");
            }

            return new AuthResult(true, CreateResponse(user.Id, user.Username, AppRoles.User));
        }

        public async Task<AuthResult> LoginAsync(LoginRequest request)
        {
            var login = request.Login.Trim().ToLowerInvariant();

            var user = await db.Users
                .Where(u => u.DeletedAt == null &&
                            (u.Email.ToLower() == login || u.Username.ToLower() == login))
                .Select(u => new { u.Id, u.Username, u.PasswordHash, RoleName = u.Role.Name })
                .FirstOrDefaultAsync();

            var passwordOk = BCrypt.Net.BCrypt.Verify(request.Password, user?.PasswordHash ?? DummyHash);

            if (user is null || !passwordOk)
                return new AuthResult(false, Error: "Nieprawidłowy login lub hasło.");   // jeden komunikat dla obu przypadków

            var now = DateTime.UtcNow;
            var bans = await db.UserSanctions.Active(now)
                .Where(s => s.UserId == user.Id && s.SanctionType.Kind == SanctionKind.Ban)
                .Select(s => s.ExpiresAt)
                .ToListAsync();

            if (bans.Count > 0)
            {
                var msg = bans.Any(e => e is null)
                    ? "Konto zostało zablokowane na stałe."
                    : $"Konto jest zablokowane do {bans.Max()!.Value:yyyy-MM-dd HH:mm} UTC.";
                return new AuthResult(false, Error: msg);
            }

            return new AuthResult(true, CreateResponse(user.Id, user.Username, user.RoleName));
        }

        private AuthResponse CreateResponse(Guid userId, string username, string role)
        {
            var (token, expiresAt) = tokens.CreateToken(userId, username, role);
            return new AuthResponse(token, expiresAt, userId, username, role);
        }
    }

