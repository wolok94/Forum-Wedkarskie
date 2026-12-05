    using backend.DTOs.Auth;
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
            var result = await authService.LoginAsync(request);
            return result.Success ? Ok(result.Response) : Unauthorized(new { error = result.Error });
        }
    }

