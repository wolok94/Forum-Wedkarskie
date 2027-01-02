using backend.Authorization;
using backend.Data;
using backend.Options;
using backend.Services;
using backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
    });

// OpenAPI + obsługa tokena JWT (przycisk "Authorize" w Swaggerze)
builder.Services.AddOpenApi(o =>
{
    o.AddDocumentTransformer((document, context, ct) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Wklej accessToken z /api/auth/login"
        };
        document.Security =
        [
            new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }
        ];
        return Task.CompletedTask;
    });
});

builder.Services.AddDbContext<ForumDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("ForumConnectionString")));

// Klucz podpisujący tokeny JWT NIE może być w repozytorium: kto go zna, może podrobić token dowolnego użytkownika.
// Poza Development trzeba go podać w zmiennej środowiskowej Jwt__Key (albo w user-secrets).
// W Development, gdy go brak, losujemy nowy przy każdym starcie. Po restarcie backendu frontend
// sam odnowi token z ciasteczka, więc użytkownik tego nie zauważy.
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException(
            "Brak klucza Jwt:Key. Ustaw zmienną środowiskową Jwt__Key na losowy tekst (co najmniej 32 bajty).");
    builder.Configuration["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
}
else if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException("Klucz Jwt:Key jest za krótki: potrzeba co najmniej 32 bajtów.");
}

builder.Services.AddAppAuthentication(builder.Configuration);
builder.Services.AddAppAuthorization();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.Configure<LoginProtectionOptions>(builder.Configuration.GetSection(LoginProtectionOptions.Section));
builder.Services.AddAppRateLimiting(builder.Configuration);
builder.Services.AddScoped<ISessionService, SessionService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();

// 2FA: kody e-mail. Bez skonfigurowanego Smtp:Host kod jest wypisywany w konsoli backendu.
builder.Services.Configure<TwoFactorOptions>(builder.Configuration.GetSection(TwoFactorOptions.Section));
builder.Services.Configure<SmtpOptions>(
    builder.Configuration.GetSection(SmtpOptions.Section));
if (builder.Configuration.GetSection(SmtpOptions.Section).Get<SmtpOptions>()?.IsConfigured == true)
    builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
else
    builder.Services.AddScoped<IEmailSender, ConsoleEmailSender>();
builder.Services.AddScoped<ITwoFactorService, TwoFactorService>();
builder.Services.AddScoped<IAccountNotifier, AccountNotifier>();
builder.Services.AddScoped<IReportService, ReportService>();

builder.Services.AddCors(o => o.AddPolicy("Frontend", p =>
    p.WithOrigins("http://localhost:4200").AllowAnyHeader().AllowAnyMethod()
        .AllowCredentials()));   // ciasteczko z refresh tokenem (/api/auth/refresh, /logout)

var app = builder.Build();  

// Kategorie i rodzaje sankcji są potrzebne zawsze: bez nich nie da się dodać posta ani nałożyć kary.
// Dane przykładowe (konta ze znanymi hasłami, posty) dodajemy tylko w Development
// albo na wyraźne życzenie: SeedDemoData=true (tak robi compose.yaml).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ForumDbContext>();
    db.Database.Migrate();
    await DatabaseSeeder.SeedReferenceDataAsync(db);
    if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("SeedDemoData"))
        await DatabaseSeeder.SeedAsync(db);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "Forum Wędkarskie API"));
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();   // przeglądarka zapamięta, że z tym serwerem łączy się tylko po https
    app.UseHttpsRedirection();
}

app.UseCors("Frontend");

app.UseAuthentication();
app.UseRateLimiter();   // po uwierzytelnieniu, bo część limitów liczy się na użytkownika
app.UseAuthorization();

app.MapControllers();

app.Run();