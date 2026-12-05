using backend.DTOs.Auth;


namespace backend.Services.Interfaces
{
    public record AuthResult(bool Success, AuthResponse? Response = null, string? Error = null);

    public interface IAuthService
    {
        Task<AuthResult> RegisterAsync(RegisterRequest request);
        Task<AuthResult> LoginAsync(LoginRequest request);
    }
}
