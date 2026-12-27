using backend.Services.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;

namespace backend.Authorization;

public static class AuthorizationSetup
{
    public static IServiceCollection AddAppAuthentication(this IServiceCollection services, IConfiguration config)
    {
        var jwt = config.GetSection("Jwt");

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt["Issuer"],
                    ValidateAudience = true,
                    ValidAudience = jwt["Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt["Key"]!)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),   // domyślnie 5 min – przy 15-minutowych tokenach to za dużo
                    RoleClaimType = ClaimTypes.Role
                };

                // Podpis i data ważności to za mało: token musi należeć do aktywnej sesji.
                // Dzięki temu wylogowanie, ban czy zmiana hasła działają od razu, a nie dopiero po wygaśnięciu tokenu.
                // Sesja musi też należeć do użytkownika z tokenu i zgadzać się jego aktualna rola,
                // inaczej podrobiony token z cudzym id albo rolą admin przeszedłby z własnym jti.
                o.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var jti = (context.SecurityToken as JsonWebToken)?.Id;
                        var role = context.Principal?.FindFirstValue(ClaimTypes.Role);
                        var sessions = context.HttpContext.RequestServices.GetRequiredService<ISessionService>();

                        if (string.IsNullOrEmpty(jti) || string.IsNullOrEmpty(role)
                            || !Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                            || !await sessions.IsActiveAsync(jti, userId, role))
                            context.Fail("Sesja wygasła lub została zakończona.");
                    }
                };
            });

        return services;
    }

    public static IServiceCollection AddAppAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            // każdy endpoint domyślnie wymaga zalogowania; publiczne oznaczamy [AllowAnonymous]
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(AppRoles.Admin))
            .AddPolicy(Policies.ModeratorOrAdmin, p => p.RequireRole(AppRoles.Moderator, AppRoles.Admin));

        return services;
    }
}
