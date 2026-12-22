namespace backend.Services.Interfaces;

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct = default);
    Task SendTwoFactorCodeAsync(string to, string code);
}
