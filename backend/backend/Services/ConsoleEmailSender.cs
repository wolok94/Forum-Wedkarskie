using backend.Services.Interfaces;

namespace backend.Services;

// Tryb deweloperski: gdy SMTP nie jest skonfigurowany, "mail" (razem z kodem 2FA) trafia do konsoli backendu.
public class ConsoleEmailSender(ILogger<ConsoleEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        logger.LogWarning("[DEV E-MAIL] Do: {To} | Temat: {Subject}\n{Body}", to, subject, body);
        return Task.CompletedTask;
    }

    public Task SendTwoFactorCodeAsync(string to, string code)
    {
        logger.LogWarning("[DEV E-MAIL] Do: {To} | Kod: {Code}", to, code);
        return Task.CompletedTask;
    }
}
