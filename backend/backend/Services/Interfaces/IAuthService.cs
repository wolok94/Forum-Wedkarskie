using backend.DTOs.Auth;
using backend.DTOs.TwoFactor;


namespace backend.Services.Interfaces
{
    public record AuthResult(
        bool Success,
        AuthResponse? Response = null,
        string? Error = null,
        TwoFactorChallengeResponse? Challenge = null,
        int? RetryAfterSeconds = null);

    public interface IAuthService
    {
        Task<AuthResult> RegisterAsync(RegisterRequest request);
        Task<AuthResult> LoginAsync(LoginRequest request, string ipAddress);
        Task<AuthResult> CompleteTwoFactorLoginAsync(TwoFactorLoginRequest request, string ipAddress);
    }
}
