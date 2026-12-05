namespace backend.Services.Interfaces;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(Guid userId, string username, string role);
}