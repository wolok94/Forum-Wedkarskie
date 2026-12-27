using System.Text.RegularExpressions;
using backend.Services.Interfaces;

namespace backend.Tests.TestInfrastructure;

public record SentEmail(string To, string Subject, string Body);

// Zamiast wysyłać maile, zapamiętuje je – test może sprawdzić adresata i odczytać kod 2FA.
public class FakeEmailSender : IEmailSender
{
    public List<SentEmail> Sent { get; } = [];
    public bool ShouldFail { get; set; }

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        if (ShouldFail) throw new InvalidOperationException("Serwer SMTP nie działa.");
        Sent.Add(new SentEmail(to, subject, body));
        return Task.CompletedTask;
    }

    public Task SendTwoFactorCodeAsync(string to, string code) =>
        SendAsync(to, "Kod logowania", $"Kod: {code}");

    public string LastCodeFor(string to) =>
        Regex.Match(Sent.Last(m => m.To == to && Regex.IsMatch(m.Body, @"\b\d{6}\b")).Body, @"\b\d{6}\b").Value;

    // poprawny format, ale na pewno inny niż wysłany
    public string WrongCodeFor(string to) => LastCodeFor(to) == "000000" ? "111111" : "000000";
}
