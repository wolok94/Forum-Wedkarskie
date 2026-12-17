namespace backend.Entities;

public static class SecurityEventTypes
{
    public const string LoginOk = "LOGIN_OK";
    public const string LoginFailed = "LOGIN_FAILED";
    public const string TwoFactorOk = "2FA_OK";
    public const string TwoFactorFailed = "2FA_FAILED";
    public const string TwoFactorCodeSent = "2FA_CODE_SENT";
    public const string TwoFactorEnabled = "2FA_ENABLED";
    public const string TwoFactorDisabled = "2FA_DISABLED";
    public const string Logout = "LOGOUT";
    public const string PasswordChanged = "PASSWORD_CHANGED";
    public const string EmailChanged = "EMAIL_CHANGED";
    public const string TokenRefreshed = "TOKEN_REFRESHED";
    public const string TokenReuseDetected = "TOKEN_REUSE";

    public static readonly string[] All =
    [
        LoginOk, LoginFailed,
        TwoFactorOk, TwoFactorFailed, TwoFactorCodeSent, TwoFactorEnabled, TwoFactorDisabled,
        Logout, PasswordChanged, EmailChanged,
        TokenRefreshed, TokenReuseDetected
    ];
}
