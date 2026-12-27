using backend.DTOs.Auth;

namespace backend.Services.Interfaces;

// Para tokenów po zalogowaniu/odświeżeniu: access token idzie w body, refresh token w ciasteczku HttpOnly.
public record SessionTokens(AuthResponse Response, string RefreshToken, DateTime RefreshExpiresAt);

// ClearCookie = false, gdy sesja wciąż żyje (np. równoległe odświeżenie w innej karcie) – nie kasujemy ciasteczka.
public record RefreshResult(bool Success, SessionTokens? Tokens = null, string? Error = null, bool ClearCookie = true);

public interface ISessionService
{
    Task<SessionTokens> StartAsync(Guid userId, string username, string role, string ipAddress);
    Task<RefreshResult> RefreshAsync(string refreshToken, string ipAddress);

    // wylogowanie: po refresh tokenie z ciasteczka albo po jti z access tokenu
    Task EndAsync(string? refreshToken, string? jti, string ipAddress);

    // np. po zmianie hasła – wylogowuje wszystkie sesje (poza bieżącą, jeśli podano jej jti)
    Task RevokeAllAsync(Guid userId, string? exceptJti = null);

    // wywoływane przy KAŻDYM żądaniu z access tokenem – dzięki temu unieważnienie sesji działa od razu
    // sesja musi należeć do userId, a użytkownik mieć teraz rolę role (oba z tokenu)
    Task<bool> IsActiveAsync(string jti, Guid userId, string role);
}
