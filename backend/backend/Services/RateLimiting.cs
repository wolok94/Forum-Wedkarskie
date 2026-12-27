using System.Security.Claims;
using System.Threading.RateLimiting;
using backend.Options;
using Microsoft.AspNetCore.RateLimiting;

namespace backend.Services;

public static class RateLimitPolicies
{
    public const string Auth = "auth";
    public const string PasswordCheck = "password-check";
    public const string Write = "write";
}

public static class RateLimiting
{
    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var limits = config.GetSection(RateLimitOptions.Section).Get<RateLimitOptions>() ?? new RateLimitOptions();

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (context, token) =>
            {
                int? wait = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? (int)Math.Ceiling(retryAfter.TotalSeconds)
                    : null;
                if (wait is not null)
                    context.HttpContext.Response.Headers.RetryAfter = wait.ToString();

                const string text = "Zbyt wiele prób. Spróbuj ponownie za chwilę.";
                // część stron frontendu czyta "error", część "message"
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new { error = text, message = text, retryAfterSeconds = wait }, token);
            };

            o.AddPolicy(RateLimitPolicies.Auth, http =>
                FixedWindow($"ip:{http.GetClientIp()}", limits.AuthPerMinute, TimeSpan.FromMinutes(1)));
            o.AddPolicy(RateLimitPolicies.PasswordCheck, http =>
                FixedWindow(UserOrIp(http), limits.PasswordChecksPer15Minutes, TimeSpan.FromMinutes(15)));
            o.AddPolicy(RateLimitPolicies.Write, http =>
                FixedWindow(UserOrIp(http), limits.WritesPerMinute, TimeSpan.FromMinutes(1)));
        });

        return services;
    }

    private static string UserOrIp(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId ? $"user:{userId}" : $"ip:{http.GetClientIp()}";

    private static RateLimitPartition<string> FixedWindow(string key, int permitLimit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0
        });
}
