using backend.DTOs.Auth;
using backend.DTOs.TwoFactor;
using backend.Services;
using backend.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;

namespace backend.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService authService, ISessionService sessions) : ControllerBase
{
    // Refresh token żyje tylko w ciasteczku HttpOnly – JavaScript (a więc i ewentualny XSS) go nie odczyta.
    // Ścieżka /api/auth: przeglądarka wysyła je wyłącznie do endpointów logowania, nie przy każdym żądaniu.
    private const string RefreshCookie = "forum_refresh";
    private const string RefreshCookiePath = "/api/auth";

    [HttpPost("register")]
    [AllowAnonymous]   // bez tego polityka domyślna z poprzedniej karty zablokowałaby rejestrację
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var result = await authService.RegisterAsync(request, HttpContext.GetClientIp());
        return result.Success ? SignedIn(result.Session!) : Conflict(new { error = result.Error });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await authService.LoginAsync(request, HttpContext.GetClientIp());

        if (result.Success)
            return result.Challenge is not null ? Ok(result.Challenge) : SignedIn(result.Session!);

        return result.RetryAfterSeconds is { } wait
            ? StatusCode(StatusCodes.Status429TooManyRequests, new { error = result.Error, retryAfterSeconds = wait })
            : Unauthorized(new { error = result.Error });
    }

    // drugi krok logowania – kod wysłany mailem po poprawnym haśle
    [HttpPost("login/2fa")]
    [AllowAnonymous]
    public async Task<IActionResult> LoginTwoFactor(TwoFactorLoginRequest request)
    {
        var result = await authService.CompleteTwoFactorLoginAsync(request, HttpContext.GetClientIp());
        return result.Success ? SignedIn(result.Session!) : Unauthorized(new { error = result.Error });
    }

    // Nowy access token na podstawie ciasteczka. Frontend woła to przy starcie aplikacji
    // (odtworzenie sesji po odświeżeniu strony) i gdy access token wygaśnie.
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh()
    {
        if (!Request.Cookies.TryGetValue(RefreshCookie, out var refreshToken) || string.IsNullOrEmpty(refreshToken))
            return NoContent();   // brak sesji to nie błąd – użytkownik po prostu nie jest zalogowany

        var result = await sessions.RefreshAsync(refreshToken, HttpContext.GetClientIp());
        if (result.Success)
            return SignedIn(result.Tokens!);

        if (result.ClearCookie)
            DeleteRefreshCookie();
        return Unauthorized(new { error = result.Error });
    }

    [HttpPost("logout")]
    [AllowAnonymous]   // wylogować musi się dać także z wygasłym access tokenem
    public async Task<IActionResult> Logout()
    {
        Request.Cookies.TryGetValue(RefreshCookie, out var refreshToken);
        var jti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;

        await sessions.EndAsync(refreshToken, jti, HttpContext.GetClientIp());
        DeleteRefreshCookie();
        return NoContent();
    }

    private OkObjectResult SignedIn(SessionTokens tokens)
    {
        Response.Cookies.Append(RefreshCookie, tokens.RefreshToken, CookieOptions(tokens.RefreshExpiresAt));
        return Ok(tokens.Response);
    }

    private void DeleteRefreshCookie() =>
        Response.Cookies.Delete(RefreshCookie, CookieOptions(expires: null));

    private CookieOptions CookieOptions(DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,          // lokalnie backend działa po http – wtedy Secure zablokowałby ciasteczko
        SameSite = SameSiteMode.Strict,    // localhost:4200 i localhost:5211 to ta sama "strona" (port się nie liczy)
        Path = RefreshCookiePath,
        Expires = expires,
        IsEssential = true
    };
}
