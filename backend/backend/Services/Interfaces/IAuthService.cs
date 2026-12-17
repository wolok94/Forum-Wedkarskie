using backend.DTOs.Auth;
using backend.DTOs.TwoFactor;

namespace backend.Services.Interfaces
{
    // Session != null -> zalogowano (tokeny do wydania); Challenge != null -> potrzebny jeszcze kod 2FA.
    public record AuthResult(
        bool Success,
        SessionTokens? Session = null,
        string? Error = null,
        TwoFactorChallengeResponse? Challenge = null,
        int? RetryAfterSeconds = null);

    public interface IAuthService
    {
        Task<AuthResult> RegisterAsync(RegisterRequest request, string ipAddress);
        Task<AuthResult> LoginAsync(LoginRequest request, string ipAddress);
        Task<AuthResult> CompleteTwoFactorLoginAsync(TwoFactorLoginRequest request, string ipAddress);
    }
}
