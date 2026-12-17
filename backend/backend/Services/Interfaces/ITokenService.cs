namespace backend.Services.Interfaces;

public interface ITokenService
{
    // jti wiąże access token z sesją (UserSessions.Jti)
    (string Token, DateTime ExpiresAt) CreateToken(Guid userId, string username, string role, string jti);
}
