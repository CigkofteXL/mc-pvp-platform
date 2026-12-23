using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.Endpoints;
using RevoltPvP.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=mcpvp.db")
           .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning)));

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<IServerStatusService, ServerStatusService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IDiscordWebhookService, DiscordWebhookService>();
builder.Services.AddHttpClient();
builder.Services.AddHttpClient<ILeaderboardService, TrTierLeaderboardService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(3);
});

// --- JWT KİMLİK DOĞRULAMA + ANLIK TOKENVERSION & WEB BAN KONTROLÜ ---
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException("Jwt:Key yapılandırılmamış veya en az 32 bayt uzunluğunda olmalıdır.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var username = context.Principal?.FindFirstValue(ClaimTypes.Name)?.Trim();
                var tvClaim = context.Principal?.FindFirstValue("tv");

                if (string.IsNullOrWhiteSpace(username))
                {
                    context.Fail("Geçersiz oturum kimliği.");
                    return;
                }

                var user = await db.Users
                    .AsNoTracking()
                    .Where(u => u.Username == username)
                    .Select(u => new { u.TokenVersion, u.Role, u.IsWebBanned })
                    .FirstOrDefaultAsync();

                if (user == null)
                {
                    context.Fail("Kullanıcı bulunamadı.");
                    return;
                }

                if (user.IsWebBanned)
                {
                    context.Fail("Hesabınız web sitesinden yasaklandı.");
                    return;
                }

                // TokenVersion (tv) uyuşmuyorsa (rol alındıysa veya şifre değiştiyse) eski JWT anında geçersiz olur
                if (!int.TryParse(tvClaim, out var tokenVersion) || tokenVersion != user.TokenVersion)
                {
                    context.Fail("Oturumunuz geçersiz kılındı. Lütfen tekrar giriş yapın.");
                    return;
                }
            }
        };
    });

// --- ROL BAZLI YETKİ POLİTİKALARI ---
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("FounderOnly", p => p.RequireRole("Kurucu"));

    options.AddPolicy("AdminOnly", p => p.RequireRole(
        "Kurucu", "Koordinatör", "Koordinator", "Yönetici", "Yonetici"
    ));

    options.AddPolicy("StaffOnly", p => p.RequireRole(
        "Kurucu", "Koordinatör", "Koordinator", "Yönetici", "Yonetici",
        "Gardiyan", "Etkinlik Yöneticisi", "Etkinlik Yoneticisi",
        "Moderatör", "Moderator"
    ));

    options.AddPolicy("SupportOnly", p => p.RequireRole(
        "Kurucu", "Koordinatör", "Koordinator", "Yönetici", "Yonetici",
        "Gardiyan", "Etkinlik Yöneticisi", "Etkinlik Yoneticisi",
        "Moderatör", "Moderator", "Rehber"
    ));
});

// --- RATE LIMITING (BRUTE-FORCE & SPAM KORUMASI) ---
static string GetClientIp(HttpContext context)
{
    if (context.Request.Headers.TryGetValue("CF-Connecting-IP", out var cfIp) && !string.IsNullOrWhiteSpace(cfIp))
        return cfIp.ToString().Trim();
    if (context.Request.Headers.TryGetValue("X-Forwarded-For", out var xff) && !string.IsNullOrWhiteSpace(xff))
        return xff.ToString().Split(',')[0].Trim();
    return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetClientIp(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("write", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GetClientIp(context),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// --- CORS ---
var configuredFrontend = (builder.Configuration["Frontend:Url"] ?? "http://localhost:4321").TrimEnd('/');
builder.Services.AddCors(options =>
{
    options.AddPolicy("PlatformCorsPolicy", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
                origin == "http://localhost:4321" ||
                origin == configuredFrontend ||
                origin.EndsWith(".trycloudflare.com"))
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// Global Hata Yakalama — Tüm beklenmeyen hataları standart JSON döndürür
app.UseExceptionHandler(errApp =>
{
    errApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new
        {
            success = false,
            message = "Sunucu tarafında beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin."
        });
    });
});

// Temel güvenlik başlıkları
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseCors("PlatformCorsPolicy");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
    db.Database.ExecuteSqlRaw("PRAGMA busy_timeout=5000;");

    // Eski sürümlerden kalma NOT NULL Battlepass sütunlarını güvenli temizle
    try
    {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) conn.Open();

        var legacyColumns = new List<string>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info(\"Users\");";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var colName = reader.GetString(1);
                if (colName.Contains("Battlepass", StringComparison.OrdinalIgnoreCase) ||
                    colName.Contains("BattlePass", StringComparison.OrdinalIgnoreCase))
                {
                    legacyColumns.Add(colName);
                }
            }
        }

        foreach (var col in legacyColumns)
        {
            using var dropCmd = conn.CreateCommand();
            dropCmd.CommandText = $"ALTER TABLE \"Users\" DROP COLUMN \"{col}\";";
            dropCmd.ExecuteNonQuery();
        }
    }
    catch
    {
        // SQLite sürümü veya şema zaten temizse sessizce geç
    }
}

app.MapGet("/api/health", () => Results.Ok(new { status = "Online", timestamp = DateTime.UtcNow }));

// Modüler Endpoint Grupları
app.MapContentEndpoints();
app.MapAdminEndpoints();
app.MapUserSocialEndpoints();
app.MapSupportAuthEndpoints();
app.MapGameBridgeEndpoints();
app.MapPhase5Endpoints();

app.Run();
