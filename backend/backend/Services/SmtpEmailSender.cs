using backend.Options;
using backend.Services.Interfaces;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace backend.Services;

public class SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _opt = options.Value;

    public async Task SendAsync(string to, string subject, string body, CancellationToken token = default)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_opt.FromName, _opt.From));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new TextPart("plain") { Text = body };

        // Bez ProtocolLogger: zapisywał cały dialog SMTP do smtp.log, czyli także treść maili z kodami 2FA.
        using var client = new SmtpClient();
        try
        {
            var secure = _opt.Port == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.StartTls;

            await client.ConnectAsync(_opt.Host, _opt.Port, secure, token);
            await client.AuthenticateAsync(_opt.Username, _opt.Password, token);
            await client.SendAsync(message, token);
        }
        finally
        {
            await client.DisconnectAsync(true, token);
        }

        logger.LogInformation("Wysłano e-mail do {To}", to);
    }

    public Task SendTwoFactorCodeAsync(string to, string code) =>
        SendAsync(
            to,
            "Twój kod logowania",
            $"Twój jednorazowy kod logowania to: {code}\n\n" +
            "Kod jest ważny przez 10 minut. Jeśli to nie Ty próbowałeś się zalogować, zignoruj tę wiadomość.",
            CancellationToken.None);
}