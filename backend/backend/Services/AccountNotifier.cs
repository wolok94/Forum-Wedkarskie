using backend.Services.Interfaces;

namespace backend.Services;

public class AccountNotifier(IEmailSender emailSender, ILogger<AccountNotifier> logger) : IAccountNotifier
{
    private const string Warning =
        "Jeśli to nie Ty, natychmiast zmień hasło i skontaktuj się z administracją forum.";

    public Task TwoFactorEnabledAsync(string email) =>
        SendAsync(email, "włączono weryfikację dwuetapową",
            "Na Twoim koncie włączono weryfikację dwuetapową. Od teraz przy logowaniu poprosimy o kod z maila.");

    public Task TwoFactorDisabledAsync(string email) =>
        SendAsync(email, "WYŁĄCZONO weryfikację dwuetapową",
            $"Na Twoim koncie wyłączono weryfikację dwuetapową. {Warning}");

    public Task PasswordChangedAsync(string email) =>
        SendAsync(email, "zmieniono hasło",
            $"Hasło do Twojego konta zostało zmienione. {Warning}");

    public async Task EmailChangedAsync(string oldEmail, string newEmail)
    {
        await SendAsync(oldEmail, "zmieniono adres e-mail",
            $"Adres e-mail Twojego konta zmieniono na {TwoFactorService.MaskEmail(newEmail)}. " +
            $"Ten adres nie będzie już dostawał wiadomości z forum. {Warning}");
        await SendAsync(newEmail, "nowy adres e-mail",
            "Ten adres jest od teraz adresem e-mail Twojego konta na Forum Wędkarskim.");
    }

    // powiadomienie jest dodatkiem – błąd wysyłki nie może cofnąć wykonanej już zmiany
    private async Task SendAsync(string to, string subject, string text)
    {
        try
        {
            await emailSender.SendAsync(to, $"Forum Wędkarskie – {subject}",
                $"Cześć!\n\n{text}\n\nForum Wędkarskie");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nie udało się wysłać powiadomienia \"{Subject}\"", subject);
        }
    }
}
