namespace backend.Entities.Enums;

public enum TwoFactorPurpose
{
    Login = 0,
    EnableTwoFactor,
    DisableTwoFactor,
    ChangePassword,
    ChangeEmail,        // kod wysłany na OBECNY adres (gdy 2FA jest włączone)
    ConfirmNewEmail     // kod wysłany na NOWY adres – potwierdza, że skrzynka działa
}
