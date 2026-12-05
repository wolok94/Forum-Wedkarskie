namespace backend.DTOs.Auth;

public record AuthResponse(string AccessToken, DateTime ExpiresAt, Guid UserId, string Username, string Role);