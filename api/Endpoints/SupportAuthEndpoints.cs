using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;
using RevoltPvP.Api.Services;

namespace RevoltPvP.Api.Endpoints;

public static class SupportAuthEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private static readonly ConcurrentDictionary<string, (string Code, DateTime ExpiresAt, int FailedAttempts)> McLoginCodes = new();
    private static readonly ConcurrentDictionary<string, (string Mode, string? LinkUsername, DateTime ExpiresAt)> DiscordOAuthStates = new();
    private static readonly ConcurrentDictionary<string, (string Username, DateTime ExpiresAt)> DiscordExchangeCodes = new();
    private const int MaxWebCodeAttempts = 5;
    private const int MaxOpenTicketsPerPlayer = 3;

    private static void PruneExpiredMemoryTokens()
    {
        var now = DateTime.UtcNow;
        foreach (var kv in DiscordOAuthStates)
            if (kv.Value.ExpiresAt < now) DiscordOAuthStates.TryRemove(kv.Key, out _);
        foreach (var kv in DiscordExchangeCodes)
            if (kv.Value.ExpiresAt < now) DiscordExchangeCodes.TryRemove(kv.Key, out _);
    }

    private static object FormatTicket(Ticket t, bool includeInternal = true)
    {
        var msgs = new List<TicketMessageItemDto>();
        try { msgs = JsonSerializer.Deserialize<List<TicketMessageItemDto>>(t.MessagesJson, JsonOpts) ?? new(); } catch { }
        if (msgs.Count == 0)
            msgs.Add(new TicketMessageItemDto { Sender = t.Username, Role = "Oyuncu", IsStaff = false, Text = t.Message, Time = t.CreatedAt.ToLocalTime().ToString("HH:mm") });

        if (!includeInternal)
            msgs = msgs.Where(m => !m.IsInternal).ToList();

        return new
        {
            id = t.Id,
            username = t.Username,
            category = t.Category,
            title = t.Title,
            message = t.Message,
            status = t.Status,
            claimedBy = t.ClaimedBy,
            createdAt = t.CreatedAt,
            messages = msgs
        };
    }

    public static void MapSupportAuthEndpoints(this WebApplication app)
    {
        // --- ANLIK OTURUM & YETKİ DOĞRULAMA (/api/auth/me) ---
        app.MapGet("/api/auth/me", async (ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == callerName);
            if (user == null) return Results.Unauthorized();

            return Results.Ok(new
            {
                username = user.Username,
                role = user.Role,
                balance = user.Balance,
                isMediaPlus = user.IsMediaPlus || user.Role.Equals("Medya+", StringComparison.OrdinalIgnoreCase),
                favoriteKit = user.FavoriteKit,
                discordTag = user.DiscordTag,
                tokenVersion = user.TokenVersion
            });
        }).RequireAuthorization();

        // --- TICKETS (JWT + SAHİPLİK / IDOR KORUMALI + SPAM LİMİTİ + DISCORD WEBHOOK) ---
        app.MapGet("/api/tickets", async (AppDbContext db) =>
            Results.Ok((await db.Tickets.OrderByDescending(t => t.CreatedAt).ToListAsync()).Select(t => FormatTicket(t, true))))
            .RequireAuthorization("SupportOnly");

        app.MapGet("/api/tickets/{username}", async (string username, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            var isStaff = SecurityHelper.IsStaffRole(callerRole);
            if (!isStaff && !callerName.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase))
                return Results.Forbid();

            var list = await db.Tickets
                .Where(t => t.Username.ToLower() == username.Trim().ToLower())
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            return Results.Ok(list.Select(t => FormatTicket(t, isStaff)));
        }).RequireAuthorization();

        app.MapPost("/api/tickets", async (CreateTicketDto dto, ClaimsPrincipal claimsUser, AppDbContext db, IDiscordWebhookService webhook) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName))
                return Results.Unauthorized();

            if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Message))
                return Results.BadRequest(new { success = false, message = "Başlık ve mesaj zorunludur." });

            var cleanTitle = dto.Title.Trim();
            var cleanMsg = dto.Message.Trim();
            if (cleanTitle.Length > 150 || cleanMsg.Length > 2000)
                return Results.BadRequest(new { success = false, message = "Başlık (max 150) veya mesaj (max 2000) çok uzun." });

            // Spam koruması: Oyuncu başına aynı anda en fazla 3 açık bilet
            if (!SecurityHelper.IsStaffRole(callerRole))
            {
                var openCount = await db.Tickets.CountAsync(t =>
                    t.Username.ToLower() == callerName.ToLower() &&
                    t.Status != "Çözüldü" &&
                    t.Status != "Kapatıldı");

                if (openCount >= MaxOpenTicketsPerPlayer)
                {
                    return Results.BadRequest(new
                    {
                        success = false,
                        message = $"Aynı anda en fazla {MaxOpenTicketsPerPlayer} açık destek biletiniz olabilir. Lütfen çözülen eski biletlerinizi kapatın."
                    });
                }
            }

            var category = string.IsNullOrWhiteSpace(dto.Category) ? "Genel" : dto.Category.Trim();
            var firstMsg = new List<TicketMessageItemDto>
            {
                new() { Sender = callerName, Role = "Oyuncu", IsStaff = false, Text = cleanMsg, Time = DateTime.Now.ToString("HH:mm") }
            };
            var ticket = new Ticket
            {
                Username = callerName,
                Category = category,
                Title = cleanTitle,
                Message = cleanMsg,
                Status = "Açık",
                MessagesJson = JsonSerializer.Serialize(firstMsg),
                CreatedAt = DateTime.UtcNow
            };
            db.Tickets.Add(ticket);
            await db.SaveChangesAsync();

            _ = webhook.SendTicketCreatedAsync(ticket.Id, callerName, category, cleanTitle, cleanMsg);

            return Results.Ok(new { success = true, message = "Destek talebi oluşturuldu!", ticketId = ticket.Id, ticket = FormatTicket(ticket, false) });
        }).RequireAuthorization().RequireRateLimiting("write");

        app.MapPost("/api/tickets/{id:int}/reply", async (int id, TicketMessageItemDto replyDto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName))
                return Results.Unauthorized();

            var ticket = await db.Tickets.FindAsync(id);
            if (ticket == null) return Results.NotFound(new { success = false, message = "Bilet bulunamadı." });

            var isStaff = SecurityHelper.IsStaffRole(callerRole);
            var isOwner = ticket.Username.Equals(callerName, StringComparison.OrdinalIgnoreCase);

            if (!isStaff && !isOwner)
                return Results.Forbid();

            var cleanText = (replyDto.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(cleanText) || cleanText.Length > 2000)
                return Results.BadRequest(new { success = false, message = "Mesaj 1 ile 2000 karakter arasında olmalıdır." });

            if (!isStaff && (ticket.Status == "Çözüldü" || ticket.Status == "Kapatıldı"))
                return Results.BadRequest(new { success = false, message = "Kapatılmış veya çözülmüş bilete yanıt yazılamaz." });

            var isInternal = isStaff && replyDto.IsInternal;

            var msgs = JsonSerializer.Deserialize<List<TicketMessageItemDto>>(ticket.MessagesJson, JsonOpts) ?? new();
            msgs.Add(new TicketMessageItemDto
            {
                Sender = callerName,
                Role = isStaff ? callerRole : "Oyuncu",
                IsStaff = isStaff,
                IsInternal = isInternal,
                Text = cleanText,
                Time = DateTime.Now.ToString("HH:mm")
            });

            ticket.MessagesJson = JsonSerializer.Serialize(msgs);
            if (!isInternal)
                ticket.Status = isStaff ? "Yanıtlandı" : "Açık";

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, ticket = FormatTicket(ticket, isStaff) });
        }).RequireAuthorization().RequireRateLimiting("write");

        // --- OYUNCUNUN KENDİ BİLETİNİ KAPATMASI ---
        app.MapPut("/api/tickets/{id:int}/close", async (int id, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName))
                return Results.Unauthorized();

            var ticket = await db.Tickets.FindAsync(id);
            if (ticket == null) return Results.NotFound(new { success = false, message = "Bilet bulunamadı." });

            var isStaff = SecurityHelper.IsStaffRole(callerRole);
            var isOwner = ticket.Username.Equals(callerName, StringComparison.OrdinalIgnoreCase);
            if (!isStaff && !isOwner)
                return Results.Forbid();

            ticket.Status = "Kapatıldı";
            var msgs = JsonSerializer.Deserialize<List<TicketMessageItemDto>>(ticket.MessagesJson, JsonOpts) ?? new();
            msgs.Add(new TicketMessageItemDto
            {
                Sender = callerName,
                Role = isStaff ? callerRole : "Oyuncu",
                IsStaff = isStaff,
                IsInternal = false,
                Text = "Bilet kullanıcı tarafından kapatıldı.",
                Time = DateTime.Now.ToString("HH:mm")
            });
            ticket.MessagesJson = JsonSerializer.Serialize(msgs);

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"Bilet #{ticket.Id} kapatıldı.", ticket = FormatTicket(ticket, isStaff) });
        }).RequireAuthorization().RequireRateLimiting("write");

        app.MapPut("/api/admin/tickets/{id:int}/status", async (int id, UpdateTicketStatusDto dto, ClaimsPrincipal claimsUser, AppDbContext db, IDiscordWebhookService webhook) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket == null) return Results.NotFound(new { success = false });

            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var previousStatus = ticket.Status;

            if (!string.IsNullOrWhiteSpace(dto.Status)) ticket.Status = dto.Status.Trim();
            if (!string.IsNullOrWhiteSpace(dto.ClaimedBy)) ticket.ClaimedBy = dto.ClaimedBy.Trim();

            if (!string.Equals(previousStatus, ticket.Status, StringComparison.OrdinalIgnoreCase) &&
                ticket.Status.Equals("Üst Birimde", StringComparison.OrdinalIgnoreCase))
            {
                db.AuditLogs.Add(new AuditLogEntry
                {
                    Actor = actorName,
                    Role = actorRole,
                    Text = $"Destek bileti #{ticket.Id} ({ticket.Username}) üst birime devredildi."
                });
                _ = webhook.SendTicketEscalatedAsync(ticket.Id, ticket.Username, ticket.Category, ticket.Title, actorName);
            }

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, status = ticket.Status, ticket = FormatTicket(ticket, true) });
        }).RequireAuthorization("SupportOnly");

        // --- DISCORD OAUTH2 (CSRF STATE + JWT'Lİ BAĞLAMA + TEK KULLANIMLIK EXCHANGE) ---
        app.MapGet("/api/auth/discord/login", (IConfiguration config) =>
        {
            PruneExpiredMemoryTokens();
            var clientId = config["Discord:ClientId"];
            var redirectUri = Uri.EscapeDataString(config["Discord:RedirectUri"] ?? "http://localhost:5000/api/auth/discord/callback");

            var state = SecurityHelper.GenerateSecureToken(32);
            DiscordOAuthStates[state] = ("login", null, DateTime.UtcNow.AddMinutes(10));

            return Results.Redirect($"https://discord.com/oauth2/authorize?client_id={clientId}&response_type=code&redirect_uri={redirectUri}&scope=identify+email&state={Uri.EscapeDataString(state)}");
        });

        app.MapPost("/api/auth/discord/link-init", (ClaimsPrincipal claimsUser, IConfiguration config) =>
        {
            PruneExpiredMemoryTokens();
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName))
                return Results.Unauthorized();

            var clientId = config["Discord:ClientId"];
            var redirectUri = Uri.EscapeDataString(config["Discord:RedirectUri"] ?? "http://localhost:5000/api/auth/discord/callback");

            var state = SecurityHelper.GenerateSecureToken(32);
            DiscordOAuthStates[state] = ("link", callerName, DateTime.UtcNow.AddMinutes(10));

            var authUrl = $"https://discord.com/oauth2/authorize?client_id={clientId}&response_type=code&redirect_uri={redirectUri}&scope=identify+email&state={Uri.EscapeDataString(state)}";
            return Results.Ok(new { success = true, authUrl });
        }).RequireAuthorization();

        app.MapGet("/api/auth/discord/callback", async (string? code, string? state, IConfiguration config, IHttpClientFactory httpFactory, AppDbContext db) =>
        {
            var frontendUrl = (config["Frontend:Url"] ?? "http://localhost:4321").TrimEnd('/');

            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
                return Results.Redirect($"{frontendUrl}/login?error=discord_code_missing");

            if (!DiscordOAuthStates.TryRemove(state, out var stateEntry) || DateTime.UtcNow > stateEntry.ExpiresAt)
                return Results.Redirect($"{frontendUrl}/login?error=discord_invalid_state");

            var client = httpFactory.CreateClient();
            var tokenRes = await client.PostAsync("https://discord.com/api/oauth2/token", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                { "client_id", config["Discord:ClientId"] ?? "" },
                { "client_secret", config["Discord:ClientSecret"] ?? "" },
                { "grant_type", "authorization_code" },
                { "code", code },
                { "redirect_uri", config["Discord:RedirectUri"] ?? "http://localhost:5000/api/auth/discord/callback" }
            }));
            if (!tokenRes.IsSuccessStatusCode)
                return Results.Redirect($"{frontendUrl}/login?error=discord_token_failed");

            var tokenData = await tokenRes.Content.ReadFromJsonAsync<DiscordTokenResponse>();
            if (tokenData == null || string.IsNullOrEmpty(tokenData.access_token))
                return Results.Redirect($"{frontendUrl}/login?error=discord_token_empty");

            client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", tokenData.access_token);
            var userRes = await client.GetAsync("https://discord.com/api/users/@me");
            var discordUser = userRes.IsSuccessStatusCode ? await userRes.Content.ReadFromJsonAsync<DiscordUserResponse>() : null;
            if (discordUser == null || string.IsNullOrWhiteSpace(discordUser.id))
                return Results.Redirect($"{frontendUrl}/login?error=discord_user_failed");

            if (stateEntry.Mode == "link" && !string.IsNullOrWhiteSpace(stateEntry.LinkUsername))
            {
                var targetUsername = stateEntry.LinkUsername.Trim();
                var userToLink = await db.Users.FirstOrDefaultAsync(u => u.Username == targetUsername);

                if (userToLink == null)
                    return Results.Redirect($"{frontendUrl}/profile/me?error=user_not_found");

                if (await db.Users.AnyAsync(u => u.DiscordId == discordUser.id && u.Id != userToLink.Id))
                    return Results.Redirect($"{frontendUrl}/profile/me?error=discord_already_linked");

                userToLink.DiscordId = discordUser.id;
                userToLink.DiscordTag = discordUser.username;
                await db.SaveChangesAsync();

                return Results.Redirect($"{frontendUrl}/profile/me?discord_linked=true");
            }

            var existingUser = await db.Users.FirstOrDefaultAsync(u => u.DiscordId == discordUser.id);
            if (existingUser != null)
            {
                var exchangeCode = SecurityHelper.GenerateSecureToken(32);
                DiscordExchangeCodes[exchangeCode] = (existingUser.Username, DateTime.UtcNow.AddMinutes(2));
                return Results.Redirect($"{frontendUrl}/login?discord_code={Uri.EscapeDataString(exchangeCode)}");
            }

            return Results.Redirect($"{frontendUrl}/login?discord_new=true");
        });

        app.MapPost("/api/auth/discord/exchange", async (JsonElement body, IAuthService authService) =>
        {
            var code = body.TryGetProperty("code", out var cP) ? cP.GetString()?.Trim() ?? "" : "";
            if (string.IsNullOrWhiteSpace(code))
                return Results.BadRequest(new { success = false, message = "Geçersiz doğrulama kodu." });

            if (!DiscordExchangeCodes.TryRemove(code, out var entry) || DateTime.UtcNow > entry.ExpiresAt)
                return Results.BadRequest(new { success = false, message = "Discord giriş kodunun süresi dolmuş. Lütfen tekrar deneyin." });

            var loginResult = await authService.LoginWithoutPasswordAsync(entry.Username);
            return loginResult.Success ? Results.Ok(loginResult) : Results.BadRequest(loginResult);
        }).RequireRateLimiting("auth");

        app.MapPost("/api/auth/login", async (LoginDto dto, IAuthService auth) =>
        {
            var r = await auth.LoginAsync(dto);
            return r.Success ? Results.Ok(r) : Results.BadRequest(r);
        }).RequireRateLimiting("auth");

        // --- MC KÖPRÜSÜ: /webcode KAYDETME (Eklenti -> API) ---
        app.MapPost("/api/auth/mc-code", (HttpRequest req, JsonElement body, IConfiguration config) =>
        {
            if (!SecurityHelper.IsValidBridgeSecret(req, config))
                return Results.Unauthorized();

            var username = body.TryGetProperty("username", out var uP) ? uP.GetString()?.Trim() ?? "" : "";
            var code = body.TryGetProperty("code", out var cP) ? cP.GetString()?.Trim() ?? "" : "";

            if (!SecurityHelper.IsValidMinecraftUsername(username) || string.IsNullOrWhiteSpace(code))
                return Results.BadRequest(new { success = false, message = "Geçerli username ve code zorunludur." });

            McLoginCodes[username.ToLowerInvariant()] = (code.ToUpperInvariant(), DateTime.UtcNow.AddMinutes(5), 0);
            return Results.Ok(new { success = true, expiresInSeconds = 300 });
        });

        // --- WEB GİRİŞ: /webcode DOĞRULAMA ---
        app.MapPost("/api/auth/mc-code/verify", async (JsonElement body, AppDbContext db, IAuthService authService) =>
        {
            var username = body.TryGetProperty("username", out var uP) ? uP.GetString()?.Trim() ?? "" : "";
            var code = body.TryGetProperty("code", out var cP) ? cP.GetString()?.Trim() ?? "" : "";

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(code))
                return Results.BadRequest(new { success = false, message = "Minecraft nicki ve oyun içi kod zorunludur." });

            var key = username.ToLowerInvariant();
            if (!McLoginCodes.TryGetValue(key, out var entry))
                return Results.BadRequest(new { success = false, message = "Bu kullanıcı için aktif bir kod bulunamadı. Oyunda /webcode yazın." });

            if (DateTime.UtcNow > entry.ExpiresAt)
            {
                McLoginCodes.TryRemove(key, out _);
                return Results.BadRequest(new { success = false, message = "Kodun süresi dolmuş. Oyunda tekrar /webcode yazın." });
            }

            if (!SecurityHelper.FixedTimeStringEquals(entry.Code, code.ToUpperInvariant()))
            {
                var attempts = entry.FailedAttempts + 1;
                if (attempts >= MaxWebCodeAttempts)
                {
                    McLoginCodes.TryRemove(key, out _);
                    return Results.BadRequest(new { success = false, message = "Çok fazla hatalı deneme! Kod iptal edildi, oyunda tekrar /webcode yazın." });
                }

                McLoginCodes[key] = (entry.Code, entry.ExpiresAt, attempts);
                return Results.BadRequest(new { success = false, message = $"Girdiğiniz kod hatalı! (Kalan deneme: {MaxWebCodeAttempts - attempts})" });
            }

            McLoginCodes.TryRemove(key, out _);

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user == null)
            {
                user = new User
                {
                    Username = username,
                    Email = $"{key}@mc.local",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString()),
                    Role = "Oyuncu",
                    CreatedAt = DateTime.UtcNow
                };
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }

            var loginResult = await authService.LoginWithoutPasswordAsync(user.Username);
            return Results.Ok(loginResult);
        }).RequireRateLimiting("auth");

        // --- MC KÖPRÜSÜ: ŞİFRE SENKRONU (+ ANLIK TOKENVERSION ARTIŞI) ---
        app.MapPost("/api/auth/mc-sync-password", async (HttpRequest req, JsonElement body, IConfiguration config, AppDbContext db) =>
        {
            if (!SecurityHelper.IsValidBridgeSecret(req, config))
                return Results.Unauthorized();

            var username = body.TryGetProperty("username", out var uP) ? uP.GetString()?.Trim() ?? "" : "";
            var password = body.TryGetProperty("password", out var pP) ? pP.GetString() ?? "" : "";

            if (!SecurityHelper.IsValidMinecraftUsername(username) || string.IsNullOrWhiteSpace(password))
                return Results.BadRequest(new { success = false, message = "Geçerli username ve password zorunludur." });

            var key = username.ToLowerInvariant();
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);

            var isAlreadyBcrypt = password.StartsWith("$2a$") || password.StartsWith("$2b$") || password.StartsWith("$2y$");
            var hashed = isAlreadyBcrypt ? password : BCrypt.Net.BCrypt.HashPassword(password);

            if (user == null)
            {
                db.Users.Add(new User
                {
                    Username = username,
                    Email = $"{key}@mc.local",
                    PasswordHash = hashed,
                    Role = "Oyuncu",
                    TokenVersion = 1,
                    CreatedAt = DateTime.UtcNow
                });
            }
            else
            {
                user.PasswordHash = hashed;
                user.TokenVersion += 1; // Şifre değiştiğinde tüm eski JWT oturumları anında düşer
            }

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        });
    }
}
