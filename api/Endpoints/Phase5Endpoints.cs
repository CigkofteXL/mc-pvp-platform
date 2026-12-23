using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;
using RevoltPvP.Api.Services;

namespace RevoltPvP.Api.Endpoints;

public static class Phase5Endpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    private static readonly Regex CreatorCodeRegex = new(@"^[A-Z0-9_]{2,20}$", RegexOptions.Compiled);

    private static bool IsSafeHttpUrl(string? url, out string normalized)
    {
        normalized = (url ?? "").Trim();
        if (string.IsNullOrWhiteSpace(normalized)) return false;
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "https://" + normalized;
        }
        return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private static string DetectPlatformFromUrl(string url, string? explicitPlatform)
    {
        if (!string.IsNullOrWhiteSpace(explicitPlatform))
            return explicitPlatform.Trim();

        var lower = url.ToLowerInvariant();
        if (lower.Contains("kick.com")) return "Kick";
        if (lower.Contains("twitch.tv")) return "Twitch";
        if (lower.Contains("youtube.com") || lower.Contains("youtu.be")) return "YouTube";
        if (lower.Contains("tiktok.com")) return "TikTok";
        return "Canlı Yayın";
    }

    public static void MapPhase5Endpoints(this WebApplication app)
    {
        // =========================================================================
        // 1. WEB BAN (SİTEDEN YASAKLAMA & YASAĞI KALDIRMA — AdminOnly)
        // =========================================================================
        app.MapGet("/api/admin/users/web-banned", async (AppDbContext db) =>
        {
            var list = await db.Users.AsNoTracking()
                .Where(u => u.IsWebBanned)
                .OrderByDescending(u => u.WebBannedAt)
                .Select(u => new
                {
                    username = u.Username,
                    role = u.Role,
                    reason = u.WebBanReason ?? "Kural ihlali",
                    bannedBy = u.WebBannedBy ?? "Yönetim",
                    bannedAt = u.WebBannedAt
                })
                .ToListAsync();

            return Results.Ok(list);
        }).RequireAuthorization("AdminOnly");

        app.MapPost("/api/admin/users/{username}/web-ban", async (string username, JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var cleanTarget = username.Trim();

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == cleanTarget);
            if (user == null)
                return Results.NotFound(new { success = false, message = "Kullanıcı bulunamadı." });

            if (user.Username.Equals(actorName, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { success = false, message = "Kendinizi web sitesinden yasaklayamazsınız." });

            if (SecurityHelper.GetRoleLevel(user.Role) <= SecurityHelper.GetRoleLevel(actorRole))
                return Results.BadRequest(new { success = false, message = "Kendinizle aynı veya daha yüksek rütbeli bir yetkiliyi yasaklayamazsınız." });

            var reason = body.TryGetProperty("reason", out var rP) ? rP.GetString()?.Trim() : null;
            if (string.IsNullOrWhiteSpace(reason)) reason = "Web sitesi kural ihlali";
            if (reason.Length > 250) reason = reason[..250];

            user.IsWebBanned = true;
            user.WebBanReason = reason;
            user.WebBannedAt = DateTime.UtcNow;
            user.WebBannedBy = actorName;
            user.TokenVersion += 1; // Aktif web oturumunu anında düşür

            db.PlayerPunishments.Add(new PlayerPunishment
            {
                Username = user.Username,
                Type = "WEB_BAN",
                Reason = reason,
                Duration = "Kalıcı",
                IssuedBy = actorName,
                Server = "web",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            });

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actorName,
                Role = actorRole,
                Text = $"{user.Username} web sitesinden yasaklandı (Web Ban). Sebep: {reason}"
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"{user.Username} web sitesinden yasaklandı ve aktif oturumu kapatıldı." });
        }).RequireAuthorization("AdminOnly").RequireRateLimiting("write");

        app.MapDelete("/api/admin/users/{username}/web-ban", async (string username, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var cleanTarget = username.Trim();

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == cleanTarget);
            if (user == null)
                return Results.NotFound(new { success = false, message = "Kullanıcı bulunamadı." });

            user.IsWebBanned = false;
            user.WebBanReason = null;
            user.WebBannedAt = null;
            user.WebBannedBy = null;

            var activeWebBans = await db.PlayerPunishments
                .Where(p => p.Username == user.Username && p.Type == "WEB_BAN" && p.IsActive)
                .ToListAsync();
            foreach (var p in activeWebBans)
            {
                p.IsActive = false;
                p.RevokedAt = DateTime.UtcNow;
                p.RevokedBy = actorName;
            }

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actorName,
                Role = actorRole,
                Text = $"{user.Username} kullanıcısının Web Ban yasağı kaldırıldı."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"{user.Username} kullanıcısının Web Ban yasağı kaldırıldı." });
        }).RequireAuthorization("AdminOnly").RequireRateLimiting("write");

        // =========================================================================
        // 2. DESTEK BİLETİ & TEKİL MESAJ KALICI SİLME (AdminOnly)
        // =========================================================================
        app.MapDelete("/api/admin/tickets/{id:int}", async (int id, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket == null)
                return Results.NotFound(new { success = false, message = "Bilet bulunamadı." });

            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);

            db.Tickets.Remove(ticket);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actorName,
                Role = actorRole,
                Text = $"Destek bileti kalıcı olarak silindi: #{ticket.Id} ({ticket.Username} - {ticket.Title})."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"Bilet #{id} kalıcı olarak silindi." });
        }).RequireAuthorization("AdminOnly");

        app.MapDelete("/api/admin/tickets/{id:int}/messages/{index:int}", async (int id, int index, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket == null)
                return Results.NotFound(new { success = false, message = "Bilet bulunamadı." });

            var msgs = JsonSerializer.Deserialize<List<TicketMessageItemDto>>(ticket.MessagesJson, JsonOpts) ?? new();
            if (index < 0 || index >= msgs.Count)
                return Results.BadRequest(new { success = false, message = "Geçersiz mesaj sırası." });

            var removed = msgs[index];
            msgs.RemoveAt(index);
            ticket.MessagesJson = JsonSerializer.Serialize(msgs);
            if (index == 0)
                ticket.Message = msgs.FirstOrDefault()?.Text ?? "[Yönetim tarafından silindi]";

            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actorName,
                Role = actorRole,
                Text = $"Bilet #{ticket.Id} içinden {removed.Sender} kullanıcısına ait mesaj silindi."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Mesaj kalıcı olarak silindi." });
        }).RequireAuthorization("AdminOnly");

        // =========================================================================
        // 3. CANLI YAYIN AKIŞ ÇUBUĞU (LIVE STREAMER TICKER)
        // =========================================================================
        app.MapGet("/api/streams/live", async (AppDbContext db) =>
        {
            var now = DateTime.UtcNow;
            var active = await db.LiveStreams.AsNoTracking()
                .Where(s => s.IsActive && s.ExpiresAt > now)
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new
                {
                    id = s.Id,
                    username = s.Username,
                    platform = s.Platform,
                    streamUrl = s.StreamUrl,
                    title = s.Title,
                    expiresAt = s.ExpiresAt
                })
                .ToListAsync();

            return Results.Ok(active);
        });

        // /yayindayim eklentisi için köprü ucu (X-Bridge-Secret)
        app.MapPost("/api/internal/streams/live", async (HttpRequest req, JsonElement body, IConfiguration config, AppDbContext db) =>
        {
            if (!SecurityHelper.IsValidBridgeSecret(req, config))
                return Results.Unauthorized();

            var username = body.TryGetProperty("username", out var uP) ? uP.GetString()?.Trim() ?? "" : "";
            var rawUrl = body.TryGetProperty("streamUrl", out var urlP) ? urlP.GetString()?.Trim() ?? "" : "";
            var platform = body.TryGetProperty("platform", out var pP) ? pP.GetString()?.Trim() : null;
            var title = body.TryGetProperty("title", out var tP) ? tP.GetString()?.Trim() : null;
            var durationMinutes = body.TryGetProperty("durationMinutes", out var dP) && dP.TryGetInt32(out var dm)
                ? Math.Clamp(dm, 15, 720)
                : 180;

            if (!SecurityHelper.IsValidMinecraftUsername(username) || !IsSafeHttpUrl(rawUrl, out var safeUrl))
                return Results.BadRequest(new { success = false, message = "Geçerli Minecraft nicki ve http/https yayın linki zorunludur." });

            var detectedPlatform = DetectPlatformFromUrl(safeUrl, platform);
            var cleanTitle = string.IsNullOrWhiteSpace(title) ? "MC PvP Canlı Yayında!" : title[..Math.Min(title.Length, 100)];

            var existing = await db.LiveStreams.FirstOrDefaultAsync(s => s.Username == username && s.IsActive);
            if (existing != null)
            {
                existing.StreamUrl = safeUrl;
                existing.Platform = detectedPlatform;
                existing.Title = cleanTitle;
                existing.ExpiresAt = DateTime.UtcNow.AddMinutes(durationMinutes);
                existing.CreatedAt = DateTime.UtcNow;
            }
            else
            {
                db.LiveStreams.Add(new LiveStream
                {
                    Username = username,
                    Platform = detectedPlatform,
                    StreamUrl = safeUrl,
                    Title = cleanTitle,
                    IsActive = true,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(durationMinutes),
                    CreatedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, username, platform = detectedPlatform, streamUrl = safeUrl });
        });

        app.MapDelete("/api/internal/streams/live/{username}", async (string username, HttpRequest req, IConfiguration config, AppDbContext db) =>
        {
            if (!SecurityHelper.IsValidBridgeSecret(req, config))
                return Results.Unauthorized();

            var active = await db.LiveStreams.Where(s => s.Username == username.Trim() && s.IsActive).ToListAsync();
            foreach (var s in active) s.IsActive = false;
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, closed = active.Count });
        });

        // Yetkili / Medya Panelinden Manuel Canlı Yayın Ekleme & Kaldırma
        app.MapPost("/api/admin/streams/live", async (JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);

            var username = body.TryGetProperty("username", out var uP) ? uP.GetString()?.Trim() ?? "" : "";
            var rawUrl = body.TryGetProperty("streamUrl", out var urlP) ? urlP.GetString()?.Trim() ?? "" : "";
            var platform = body.TryGetProperty("platform", out var pP) ? pP.GetString()?.Trim() : null;
            var title = body.TryGetProperty("title", out var tP) ? tP.GetString()?.Trim() : null;
            var durationMinutes = body.TryGetProperty("durationMinutes", out var dP) && dP.TryGetInt32(out var dm)
                ? Math.Clamp(dm, 15, 720)
                : 180;

            if (string.IsNullOrWhiteSpace(username) || !IsSafeHttpUrl(rawUrl, out var safeUrl))
                return Results.BadRequest(new { success = false, message = "Geçerli yayıncı adı ve http/https yayın linki zorunludur." });

            var detectedPlatform = DetectPlatformFromUrl(safeUrl, platform);
            var cleanTitle = string.IsNullOrWhiteSpace(title) ? "MC PvP Canlı Yayında!" : title[..Math.Min(title.Length, 100)];

            var existing = await db.LiveStreams.FirstOrDefaultAsync(s => s.Username == username && s.IsActive);
            if (existing != null)
            {
                existing.StreamUrl = safeUrl;
                existing.Platform = detectedPlatform;
                existing.Title = cleanTitle;
                existing.ExpiresAt = DateTime.UtcNow.AddMinutes(durationMinutes);
                existing.CreatedAt = DateTime.UtcNow;
            }
            else
            {
                db.LiveStreams.Add(new LiveStream
                {
                    Username = username,
                    Platform = detectedPlatform,
                    StreamUrl = safeUrl,
                    Title = cleanTitle,
                    IsActive = true,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(durationMinutes),
                    CreatedAt = DateTime.UtcNow
                });
            }

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actorName,
                Role = actorRole,
                Text = $"Canlı yayın akış çubuğuna eklendi: {username} ({detectedPlatform})."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"{username} canlı yayın çubuğuna eklendi!" });
        }).RequireAuthorization("StaffOnly").RequireRateLimiting("write");

        app.MapDelete("/api/admin/streams/live/{id:int}", async (int id, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var stream = await db.LiveStreams.FindAsync(id);
            if (stream == null)
                return Results.NotFound(new { success = false, message = "Yayın kaydı bulunamadı." });

            stream.IsActive = false;
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Canlı yayın çubuğundan kaldırıldı: {stream.Username}."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"{stream.Username} yayından kaldırıldı." });
        }).RequireAuthorization("StaffOnly");

        // =========================================================================
        // 4. CREATOR KODLARI (YAYINCI ORTAKLIĞI & OTOMATİK KOMİSYON)
        // =========================================================================
        app.MapGet("/api/creator-codes/validate/{code}", async (string code, AppDbContext db) =>
        {
            var clean = (code ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(clean))
                return Results.NotFound(new { valid = false, message = "Kod boş olamaz." });

            var found = await db.CreatorCodes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Code == clean && c.IsActive);

            if (found == null)
                return Results.NotFound(new { valid = false, message = "Geçersiz veya pasif Creator kodu." });

            return Results.Ok(new
            {
                valid = true,
                code = found.Code,
                ownerUsername = found.OwnerUsername,
                commissionPercent = found.CommissionPercent
            });
        });

        app.MapGet("/api/admin/creator-codes", async (AppDbContext db) =>
        {
            var list = await db.CreatorCodes.AsNoTracking()
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();
            return Results.Ok(list);
        }).RequireAuthorization("AdminOnly");

        app.MapPost("/api/admin/creator-codes", async (JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var actorName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin";
            var actorRole = SecurityHelper.GetAuthenticatedRole(claimsUser);

            var code = body.TryGetProperty("code", out var cP) ? cP.GetString()?.Trim().ToUpperInvariant() ?? "" : "";
            var owner = body.TryGetProperty("ownerUsername", out var oP) ? oP.GetString()?.Trim() ?? "" : "";
            var percent = body.TryGetProperty("commissionPercent", out var pP) && pP.TryGetInt32(out var pct)
                ? Math.Clamp(pct, 1, 30)
                : 10;

            if (!CreatorCodeRegex.IsMatch(code))
                return Results.BadRequest(new { success = false, message = "Creator kodu 2-20 karakter, sadece harf/rakam/_ olmalıdır." });

            if (!SecurityHelper.IsValidMinecraftUsername(owner))
                return Results.BadRequest(new { success = false, message = "Geçerli bir yayıncı Minecraft kullanıcı adı girin." });

            var ownerUser = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == owner);
            if (ownerUser == null)
                return Results.NotFound(new { success = false, message = $"{owner} adına kayıtlı kullanıcı bulunamadı." });

            if (await db.CreatorCodes.AnyAsync(c => c.Code == code))
                return Results.BadRequest(new { success = false, message = $"{code} kodu zaten tanımlı!" });

            var entity = new CreatorCode
            {
                Code = code,
                OwnerUsername = ownerUser.Username,
                CommissionPercent = percent,
                IsActive = true,
                CreatedBy = actorName,
                CreatedAt = DateTime.UtcNow
            };
            db.CreatorCodes.Add(entity);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actorName,
                Role = actorRole,
                Text = $"Yeni Creator Kodu oluşturuldu: {code} -> {ownerUser.Username} (%{percent} kredi komisyon)."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"Creator kodu {code} ({ownerUser.Username}, %{percent}) oluşturuldu!", item = entity });
        }).RequireAuthorization("AdminOnly").RequireRateLimiting("write");

        app.MapDelete("/api/admin/creator-codes/{id:int}", async (int id, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var item = await db.CreatorCodes.FindAsync(id);
            if (item == null)
                return Results.NotFound(new { success = false, message = "Creator kodu bulunamadı." });

            db.CreatorCodes.Remove(item);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Creator kodu silindi: {item.Code} ({item.OwnerUsername})."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"Creator kodu {item.Code} silindi." });
        }).RequireAuthorization("AdminOnly");

        // =========================================================================
        // 5. OYUN İÇİ /DAVET (REFERRAL) ÖDÜL KÖPRÜSÜ (X-Bridge-Secret)
        // =========================================================================
        app.MapPost("/api/internal/referral/reward", async (HttpRequest req, JsonElement body, IConfiguration config, AppDbContext db) =>
        {
            if (!SecurityHelper.IsValidBridgeSecret(req, config))
                return Results.Unauthorized();

            var inviterName = body.TryGetProperty("inviterUsername", out var i1) ? i1.GetString()?.Trim() ?? "" : "";
            var invitedName = body.TryGetProperty("invitedUsername", out var i2) ? i2.GetString()?.Trim() ?? "" : "";
            var inviterReward = body.TryGetProperty("inviterRewardRd", out var r1) && r1.TryGetInt32(out var v1) ? Math.Clamp(v1, 0, 500) : 10;
            var invitedReward = body.TryGetProperty("invitedRewardRd", out var r2) && r2.TryGetInt32(out var v2) ? Math.Clamp(v2, 0, 500) : 5;
            var note = body.TryGetProperty("note", out var nP) ? nP.GetString()?.Trim() : null;

            if (!SecurityHelper.IsValidMinecraftUsername(inviterName) || !SecurityHelper.IsValidMinecraftUsername(invitedName))
                return Results.BadRequest(new { success = false, message = "Geçerli davet eden ve davet edilen nickleri zorunludur." });

            if (inviterName.Equals(invitedName, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { success = false, message = "Oyuncu kendini davet edemez." });

            if (await db.ReferralRecords.AnyAsync(r => r.InvitedUsername == invitedName))
                return Results.BadRequest(new { success = false, message = "Bu oyuncu için davet ödülü daha önce verilmiş." });

            var inviter = await db.Users.FirstOrDefaultAsync(u => u.Username == inviterName);
            if (inviter == null)
            {
                inviter = new User
                {
                    Username = inviterName,
                    Email = $"{inviterName.ToLowerInvariant()}@mc.local",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString()),
                    Role = "Oyuncu",
                    CreatedAt = DateTime.UtcNow
                };
                db.Users.Add(inviter);
            }

            var invited = await db.Users.FirstOrDefaultAsync(u => u.Username == invitedName);
            if (invited == null)
            {
                invited = new User
                {
                    Username = invitedName,
                    Email = $"{invitedName.ToLowerInvariant()}@mc.local",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString()),
                    Role = "Oyuncu",
                    CreatedAt = DateTime.UtcNow
                };
                db.Users.Add(invited);
            }

            if (inviterReward > 0)
            {
                inviter.Balance += inviterReward;
                db.WalletTransactions.Add(new WalletTransaction
                {
                    Username = inviter.Username,
                    Amount = inviterReward,
                    BalanceAfter = inviter.Balance,
                    Type = "REFERRAL",
                    Description = $"Arkadaşını Getir ödülü ({invited.Username} davet edildi)",
                    CreatedAt = DateTime.UtcNow
                });
            }

            if (invitedReward > 0)
            {
                invited.Balance += invitedReward;
                db.WalletTransactions.Add(new WalletTransaction
                {
                    Username = invited.Username,
                    Amount = invitedReward,
                    BalanceAfter = invited.Balance,
                    Type = "REFERRAL",
                    Description = $"Davet hoş geldin ödülü ({inviter.Username} davetiyle)",
                    CreatedAt = DateTime.UtcNow
                });
            }

            db.ReferralRecords.Add(new ReferralRecord
            {
                InviterUsername = inviter.Username,
                InvitedUsername = invited.Username,
                InviterRewardRd = inviterReward,
                InvitedRewardRd = invitedReward,
                Note = note,
                CreatedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return Results.Ok(new
            {
                success = true,
                inviterUsername = inviter.Username,
                inviterNewBalance = inviter.Balance,
                invitedUsername = invited.Username,
                invitedNewBalance = invited.Balance
            });
        });
    }
}
