namespace backend.Services.Interfaces;

// Powiadomienia mailowe o zmianach bezpieczeństwa konta – użytkownik dowie się, jeśli to nie on.
public interface IAccountNotifier
{
    Task TwoFactorEnabledAsync(string email);
    Task TwoFactorDisabledAsync(string email);
    Task PasswordChangedAsync(string email);
    Task EmailChangedAsync(string oldEmail, string newEmail);
}
