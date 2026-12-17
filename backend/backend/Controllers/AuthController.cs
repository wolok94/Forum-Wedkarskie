    using backend.DTOs.Auth;
    using backend.DTOs.TwoFactor;
    using backend.Services;
    using backend.Services.Interfaces;
    using global::backend.Services.Interfaces;
    using Microsoft.AspNetCore.Authorization;
    using Microsoft.AspNetCore.Mvc;

    namespace backend.Controllers;

    [ApiController]
    [Route("api/auth")]
    public class AuthController(IAuthService authService) : ControllerBase
    {
        [HttpPost("register")]
        [AllowAnonymous]   // bez tego polityka domyślna z poprzedniej karty zablokowałaby rejestrację
        public async Task<IActionResult> Register(RegisterRequest request)
        {
            var result = await authService.RegisterAsync(request);
            return result.Success ? Ok(result.Response) : Conflict(new { error = result.Error });
        }

        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login(LoginRequest request)
        {
            var result = await authService.LoginAsync(request, HttpContext.GetClientIp());

            if (result.Success)
                return result.Challenge is not null ? Ok(result.Challenge) : Ok(result.Response);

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
            return result.Success ? Ok(result.Response) : Unauthorized(new { error = result.Error });
        }
    }

