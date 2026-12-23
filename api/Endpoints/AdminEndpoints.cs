using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;
using RevoltPvP.Api.Services;

namespace RevoltPvP.Api.Endpoints;

public static class AdminEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    private const string EpinAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static string GenerateRandomCodeSegment(int length)
    {
        Span<char> chars = stackalloc char[length];
        for (int i = 0; i < length; i++)
        {
            chars[i] = EpinAlphabet[RandomNumberGenerator.GetInt32(EpinAlphabet.Length)];
        }
        return new string(chars);
    }

    private static async Task TryTrackPunishmentFromCommandAsync(string command, string server, string issuerName, AppDbContext db)
    {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return;

        var verb = parts[0].ToLowerInvariant();
        var target = parts[1].Trim();
        if (!SecurityHelper.IsValidMinecraftUsername(target)) return;

        if (verb is "unban" or "unmute")
        {
            var types = verb == "unban" ? new[] { "BAN", "TEMPBAN" } : new[] { "MUTE", "TEMPMUTE" };
            var activeRecords = await db.PlayerPunishments
                .Where(p => p.Username == target && p.IsActive && types.Contains(p.Type))
                .ToListAsync();

            foreach (var rec in activeRecords)
            {
                rec.IsActive = false;
                rec.RevokedAt = DateTime.UtcNow;
                rec.RevokedBy = issuerName;
            }
            return;
        }

        if (verb is "tempban" or "tempmute")
        {
            var duration = parts.Length >= 3 ? parts[2] : "Süreli";
            var reason = parts.Length >= 4 ? string.Join(' ', parts.Skip(3)) : "Kural İhlali";
            db.PlayerPunishments.Add(new PlayerPunishment
            {
                Username = target,
                Type = verb.ToUpperInvariant(),
                Duration = duration,
                Reason = reason,
                IssuedBy = issuerName,
                Server = server,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = SecurityHelper.ParseDurationToExpiryUtc(duration)
            });
        }
        else if (verb is "ban" or "mute" or "kick" or "warn")
        {
            var reason = parts.Length >= 3 ? string.Join(' ', parts.Skip(2)) : "Kural İhlali";
            db.PlayerPunishments.Add(new PlayerPunishment
            {
                Username = target,
                Type = verb.ToUpperInvariant(),
                Duration = verb is "ban" or "mute" ? "Kalıcı" : "-",
                Reason = reason,
                IssuedBy = issuerName,
                Server = server,
                IsActive = verb is "ban" or "mute",
                CreatedAt = DateTime.UtcNow
            });
        }
    }

    public static void MapAdminEndpoints(this WebApplication app)
    {
        // --- MERKEZİ VERİTABANI DENETİM KAYDI (AUDIT LOGS - ADMIN ONLY) ---
        app.MapGet("/api/admin/audit-logs", async (AppDbContext db, string? q, string? actor, int? limit) =>
        {
            var take = Math.Clamp(limit ?? 100, 1, 300);
            var query = db.AuditLogs.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(actor))
            {
                var a = actor.Trim().ToLower();
                query = query.Where(l => l.Actor.ToLower().Contains(a));
            }

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                query = query.Where(l =>
                    l.Text.ToLower().Contains(term) ||
                    l.Actor.ToLower().Contains(term) ||
                    l.Role.ToLower().Contains(term));
            }

            var logs = await query
                .OrderByDescending(l => l.Id)
                .Take(take)
                .Select(l => new
                {
                    id = l.Id,
                    actor = l.Actor,
                    role = l.Role,
                    text = l.Text,
                    createdAt = l.CreatedAt
                })
                .ToListAsync();

            return Results.Ok(logs);
        }).RequireAuthorization("AdminOnly");

        // --- KURUCU: KİLİTLENMEYEN CANLI SQLITE YEDEK İNDİRME (VACUUM INTO) ---
        app.MapGet("/api/admin/backup/database", async (ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var issuerName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Kurucu";
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);

            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            var tempPath = Path.Combine(Path.GetTempPath(), $"mcpvp-backup-{Guid.NewGuid():N}.db");

            try
            {
                var escapedPath = tempPath.Replace("'", "''");
                await db.Database.ExecuteSqlRawAsync($"VACUUM INTO '{escapedPath}';");

                var bytes = await File.ReadAllBytesAsync(tempPath);

                db.AuditLogs.Add(new AuditLogEntry
                {
                    Actor = issuerName,
                    Role = issuerRole,
                    Text = $"Canlı SQLite veritabanı yedeği indirildi (mcpvp-backup-{stamp}.db, {bytes.Length / 1024} KB)."
                });
                await db.SaveChangesAsync();

                return Results.File(bytes, "application/x-sqlite3", $"mcpvp-backup-{stamp}.db");
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            }
        }).RequireAuthorization("FounderOnly");

        // --- GERÇEK YETKİLİ KADROSU (ADMIN ONLY) ---
        app.MapGet("/api/staff", async (AppDbContext db) =>
        {
            var staff = await db.Users
                .Where(u => u.Role != "Oyuncu" && u.Role != "Player" && !string.IsNullOrEmpty(u.Role))
                .Select(u => new { username = u.Username, webRole = u.Role })
                .ToListAsync();
            return Results.Ok(staff);
        }).RequireAuthorization("AdminOnly");

        // --- KADRO ROL ATAMA (+ ANLIK TOKENVERSION İPTALİ) ---
        app.MapPost("/api/staff/assign-role", async (AssignRoleDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var username = (dto.Username ?? "").Trim();
            var requestedRole = string.IsNullOrWhiteSpace(dto.Role) ? "Oyuncu" : dto.Role.Trim();
            var targetServer = string.IsNullOrWhiteSpace(dto.Server) ? "all" : dto.Server.Trim();

            if (!SecurityHelper.IsValidMinecraftUsername(username))
                return Results.BadRequest(new { success = false, message = "Geçersiz Minecraft kullanıcı adı! (3-16 karakter, harf/rakam/_)" });

            if (!SecurityHelper.TryMapRoleToMcGroup(requestedRole, out var targetRole, out var mcGroup))
                return Results.BadRequest(new { success = false, message = "Geçersiz rol adı!" });

            var issuerName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yönetim";
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);

            int issuerLvl = SecurityHelper.GetRoleLevel(issuerRole);
            int targetLvl = SecurityHelper.GetRoleLevel(targetRole);

            if (issuerLvl != 1 && targetLvl <= issuerLvl)
                return Results.BadRequest(new { success = false, message = "Kendi rolünüzü veya üstündeki bir rolü atayamazsınız!" });

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
            if (user != null)
            {
                int existingTargetLvl = SecurityHelper.GetRoleLevel(user.Role);
                if (issuerLvl != 1 && existingTargetLvl <= issuerLvl)
                    return Results.BadRequest(new { success = false, message = "Kendi seviyenizdeki veya üstünüzdeki bir yetkilinin rolünü değiştiremezsiniz!" });

                var roleChanged = !string.Equals(user.Role, targetRole, StringComparison.OrdinalIgnoreCase);
                user.Role = targetRole;
                user.IsMediaPlus = targetRole.Equals("Medya+", StringComparison.OrdinalIgnoreCase);
                if (roleChanged)
                {
                    user.TokenVersion += 1; // Eski JWT anında geçersiz kılınır
                }
            }

            var cmd = $"lp user {username} parent set {mcGroup}";

            foreach (var srv in SecurityHelper.ResolveTargetServers(targetServer))
            {
                db.PendingCommands.Add(new PendingCommand
                {
                    Command = cmd,
                    Server = srv,
                    IssuedBy = issuerName,
                    Status = "BEKLİYOR"
                });
            }

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = issuerName,
                Role = issuerRole,
                Text = $"{username} kullanıcısına {targetRole} (MC: {mcGroup}) rolü atandı."
            });
            await db.SaveChangesAsync();

            return Results.Ok(new { success = true, message = $"{username} rolü {targetRole} olarak güncellendi!" });
        }).RequireAuthorization("AdminOnly");

        // --- OYUNCU SİCİLİ: CEZA GEÇMİŞİ & MESAJ KAYITLARI (ADMIN JWT VEYA BRIDGE SECRET) ---
        app.MapGet("/api/admin/players/{username}/record", async (HttpContext ctx, string username, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var cleanUser = username.Trim();
            if (!SecurityHelper.IsValidMinecraftUsername(cleanUser))
                return Results.BadRequest(new { success = false, message = "Geçersiz oyuncu kullanıcı adı." });

            var now = DateTime.UtcNow;
            var userEntity = await db.Users.FirstOrDefaultAsync(u => u.Username == cleanUser);

            var punishmentsRaw = await db.PlayerPunishments
                .Where(p => p.Username == cleanUser)
                .OrderByDescending(p => p.CreatedAt)
                .Take(100)
                .ToListAsync();

            var punishments = punishmentsRaw.Select(p =>
            {
                var isExpired = p.ExpiresAt.HasValue && p.ExpiresAt.Value <= now;
                var active = p.IsActive && !isExpired;
                return new
                {
                    id = p.Id,
                    type = p.Type,
                    reason = p.Reason,
                    duration = p.Duration,
                    issuedBy = p.IssuedBy,
                    server = p.Server,
                    isActive = active,
                    statusLabel = active ? "Aktif" : (p.RevokedAt.HasValue ? "Kaldırıldı" : "Sona Erdi"),
                    createdAt = p.CreatedAt,
                    expiresAt = p.ExpiresAt,
                    revokedAt = p.RevokedAt,
                    revokedBy = p.RevokedBy
                };
            }).ToList();

            var bridgeMessages = await db.PlayerMessageLogs
                .Where(m => m.Username == cleanUser)
                .OrderByDescending(m => m.CreatedAt)
                .Take(50)
                .Select(m => new
                {
                    source = m.Source,
                    channel = m.Channel,
                    content = m.Content,
                    createdAt = m.CreatedAt
                })
                .ToListAsync();

            var wallMessages = await db.WallPosts
                .Where(w => w.AuthorUsername.ToLower() == cleanUser.ToLower())
                .OrderByDescending(w => w.CreatedAt)
                .Take(25)
                .Select(w => new
                {
                    source = "Site Duvarı",
                    channel = $"@{w.TargetUsername} duvarı",
                    content = w.Text,
                    createdAt = w.CreatedAt
                })
                .ToListAsync();

            var userTickets = await db.Tickets
                .Where(t => t.Username.ToLower() == cleanUser.ToLower())
                .OrderByDescending(t => t.CreatedAt)
                .Take(20)
                .ToListAsync();

            var ticketMessages = new List<object>();
            foreach (var t in userTickets)
            {
                var msgs = new List<TicketMessageItemDto>();
                try { msgs = JsonSerializer.Deserialize<List<TicketMessageItemDto>>(t.MessagesJson, JsonOpts) ?? new(); } catch { }
                foreach (var m in msgs.Where(x => !x.IsStaff && !x.IsInternal))
                {
                    ticketMessages.Add(new
                    {
                        source = "Destek Bileti",
                        channel = $"Bilet #{t.Id} ({t.Category})",
                        content = m.Text,
                        createdAt = t.CreatedAt
                    });
                }
            }

            var allMessages = bridgeMessages.Cast<object>()
                .Concat(wallMessages.Cast<object>())
                .Concat(ticketMessages)
                .OrderByDescending(item => (DateTime)item.GetType().GetProperty("createdAt")!.GetValue(item)!)
                .Take(60)
                .ToList();

            return Results.Ok(new
            {
                username = cleanUser,
                userProfile = userEntity == null ? null : new
                {
                    username = userEntity.Username,
                    role = userEntity.Role,
                    balance = userEntity.Balance,
                    favoriteKit = userEntity.FavoriteKit,
                    discordTag = userEntity.DiscordTag,
                    createdAt = userEntity.CreatedAt
                },
                summary = new
                {
                    totalPunishments = punishments.Count,
                    activePunishments = punishments.Count(p => p.isActive),
                    totalBans = punishments.Count(p => p.type is "BAN" or "TEMPBAN"),
                    totalMutes = punishments.Count(p => p.type is "MUTE" or "TEMPMUTE"),
                    totalMessages = allMessages.Count
                },
                punishments,
                messages = allMessages
            });
        });

        // --- OYUN KÖPRÜSÜ: CEZA & MESAJ KAYDI GÖNDERİMİ ---
        app.MapPost("/api/internal/player-records/punishment", async (HttpContext ctx, CreatePunishmentRecordDto dto, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var cleanUser = (dto.Username ?? "").Trim();
            if (!SecurityHelper.IsValidMinecraftUsername(cleanUser) || string.IsNullOrWhiteSpace(dto.Reason))
                return Results.BadRequest(new { success = false, message = "Geçerli kullanıcı adı ve sebep zorunludur." });

            var cleanType = (dto.Type ?? "MUTE").Trim().ToUpperInvariant();
            var duration = string.IsNullOrWhiteSpace(dto.Duration) ? "Kalıcı" : dto.Duration.Trim();
            var entry = new PlayerPunishment
            {
                Username = cleanUser,
                Type = cleanType,
                Reason = dto.Reason.Trim(),
                Duration = duration,
                IssuedBy = string.IsNullOrWhiteSpace(dto.IssuedBy) ? (SecurityHelper.GetAuthenticatedUsername(ctx.User) ?? "Köprü") : dto.IssuedBy.Trim(),
                Server = string.IsNullOrWhiteSpace(dto.Server) ? "all" : dto.Server.Trim().ToLowerInvariant(),
                IsActive = dto.IsActive ?? (cleanType is "BAN" or "TEMPBAN" or "MUTE" or "TEMPMUTE"),
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = dto.ExpiresAt ?? SecurityHelper.ParseDurationToExpiryUtc(duration)
            };

            db.PlayerPunishments.Add(entry);
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, id = entry.Id });
        });

        app.MapPost("/api/internal/player-records/message", async (HttpContext ctx, CreatePlayerMessageLogDto dto, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var cleanUser = (dto.Username ?? "").Trim();
            var content = (dto.Content ?? "").Trim();
            if (!SecurityHelper.IsValidMinecraftUsername(cleanUser) || string.IsNullOrWhiteSpace(content))
                return Results.BadRequest(new { success = false, message = "Geçerli kullanıcı adı ve mesaj içeriği zorunludur." });

            var entry = new PlayerMessageLog
            {
                Username = cleanUser,
                Source = string.IsNullOrWhiteSpace(dto.Source) ? "Minecraft" : dto.Source.Trim(),
                Channel = string.IsNullOrWhiteSpace(dto.Channel) ? "global" : dto.Channel.Trim(),
                Content = content.Length > 500 ? content[..500] : content,
                CreatedAt = dto.CreatedAt ?? DateTime.UtcNow
            };

            db.PlayerMessageLogs.Add(entry);
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, id = entry.Id });
        });

        // --- KUPON / E-PİN YÖNETİMİ + TOPLU E-PİN ÜRETİCİ (KURUCU & KOORDİNATÖR) ---
        app.MapGet("/api/admin/promos", async (ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (SecurityHelper.GetRoleLevel(issuerRole) > 2)
                return Results.Forbid();

            var list = await db.PromoCodes.OrderByDescending(p => p.CreatedAt).Take(100).ToListAsync();
            return Results.Ok(list);
        }).RequireAuthorization("AdminOnly");

        app.MapPost("/api/admin/promos", async (JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var issuerName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Kurucu";

            if (SecurityHelper.GetRoleLevel(issuerRole) > 2)
                return Results.Forbid();

            var code = body.TryGetProperty("code", out var cP) ? cP.GetString()?.Trim().ToUpperInvariant() ?? "" : "";
            if (string.IsNullOrWhiteSpace(code) || code.Length > 40)
                return Results.BadRequest(new { success = false, message = "Geçerli bir kupon kodu girin." });

            var rdAmount = body.TryGetProperty("rdAmount", out var rdP) && rdP.TryGetInt32(out var rdVal) ? rdVal : 50;
            var maxUses = body.TryGetProperty("maxUses", out var mP) && mP.TryGetInt32(out var maxVal) ? maxVal : 1;

            if (rdAmount <= 0 || rdAmount > 100000 || maxUses <= 0 || maxUses > 10000)
                return Results.BadRequest(new { success = false, message = "Geçersiz kredi miktarı veya kullanım limiti." });

            if (await db.PromoCodes.AnyAsync(p => p.Code == code))
                return Results.BadRequest(new { success = false, message = "Bu kupon kodu zaten mevcut." });

            var rewardLabel = body.TryGetProperty("rewardLabel", out var rlP) && !string.IsNullOrWhiteSpace(rlP.GetString())
                ? rlP.GetString()!.Trim()
                : $"{rdAmount} Kredi";

            db.PromoCodes.Add(new PromoCode
            {
                Code = code,
                RewardLabel = rewardLabel,
                RdAmount = rdAmount,
                MaxUses = maxUses,
                CreatedBy = issuerName,
                CreatedAt = DateTime.UtcNow
            });
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = issuerName,
                Role = issuerRole,
                Text = $"Yeni kupon/E-Pin üretildi: {code} ({rdAmount} Kredi, Limit: {maxUses})."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization("AdminOnly");

        app.MapPost("/api/admin/promos/bulk", async (BulkPromoRequestDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var issuerName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Kurucu";

            if (SecurityHelper.GetRoleLevel(issuerRole) > 2)
                return Results.Forbid();

            if (dto.Count < 1 || dto.Count > 100)
                return Results.BadRequest(new { success = false, message = "Tek seferde 1 ile 100 arasında E-Pin üretebilirsiniz." });

            if (dto.RdAmount <= 0 || dto.RdAmount > 100_000 || dto.MaxUses <= 0 || dto.MaxUses > 10_000)
                return Results.BadRequest(new { success = false, message = "Geçersiz kredi miktarı veya kullanım limiti." });

            var rawPrefix = new string((dto.Prefix ?? "PVP").Trim().ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            var prefix = string.IsNullOrWhiteSpace(rawPrefix) ? "PVP" : rawPrefix[..Math.Min(rawPrefix.Length, 10)];
            var rewardLabel = string.IsNullOrWhiteSpace(dto.RewardLabel) ? $"{dto.RdAmount} Kredi" : dto.RewardLabel.Trim();

            var existingSet = new HashSet<string>(
                await db.PromoCodes.Select(p => p.Code).ToListAsync(),
                StringComparer.OrdinalIgnoreCase);

            var generatedCodes = new List<string>(dto.Count);
            var now = DateTime.UtcNow;

            int guard = 0;
            while (generatedCodes.Count < dto.Count && guard < dto.Count * 10)
            {
                guard++;
                var candidate = $"{prefix}-{dto.RdAmount}-{GenerateRandomCodeSegment(4)}-{GenerateRandomCodeSegment(4)}";
                if (!existingSet.Add(candidate)) continue;

                generatedCodes.Add(candidate);
                db.PromoCodes.Add(new PromoCode
                {
                    Code = candidate,
                    RewardLabel = rewardLabel,
                    RdAmount = dto.RdAmount,
                    MaxUses = dto.MaxUses,
                    CreatedBy = issuerName,
                    CreatedAt = now
                });
            }

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = issuerName,
                Role = issuerRole,
                Text = $"Toplu E-Pin üretildi: {generatedCodes.Count} adet x {dto.RdAmount} Kredi (Önek: {prefix}, Limit: {dto.MaxUses})."
            });

            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                success = true,
                count = generatedCodes.Count,
                rdAmount = dto.RdAmount,
                codes = generatedCodes
            });
        }).RequireAuthorization("AdminOnly");

        // --- SUNUCU EMİR KUYRUĞU ---
        app.MapGet("/api/internal/commands", async (HttpContext ctx, IConfiguration config, AppDbContext db, bool? onlyPending, string? server) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isStaffJwt = SecurityHelper.IsStaffRole(SecurityHelper.GetAuthenticatedRole(ctx.User));

            if (!isBridge && !isStaffJwt)
                return Results.Unauthorized();

            var query = db.PendingCommands.AsQueryable();
            if (onlyPending == true) query = query.Where(c => c.Status == "BEKLİYOR");
            if (!string.IsNullOrWhiteSpace(server))
            {
                var srv = server.Trim().ToLowerInvariant();
                query = query.Where(c => c.Server == srv);
            }

            return Results.Ok(await query.OrderByDescending(c => c.CreatedAt).Take(50).ToListAsync());
        });

        app.MapPost("/api/internal/commands", async (PushCommandDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            if (!SecurityHelper.IsValidSafeCommand(dto.Command, out var command))
                return Results.BadRequest(new { success = false, message = "Geçersiz veya tehlikeli komut formatı!" });

            var issuerName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Panel";
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);

            if (!SecurityHelper.IsCommandAllowedForRole(command, issuerRole))
                return Results.Json(new { success = false, message = "Bu komutu çalıştırmak için yetkiniz bulunmuyor!" }, statusCode: StatusCodes.Status403Forbidden);

            var server = string.IsNullOrWhiteSpace(dto.Server) ? "all" : dto.Server.Trim().ToLowerInvariant();
            var createdIds = new List<int>();
            foreach (var srv in SecurityHelper.ResolveTargetServers(server))
            {
                var entry = new PendingCommand
                {
                    Command = command,
                    Server = srv,
                    IssuedBy = issuerName,
                    Status = "BEKLİYOR"
                };
                db.PendingCommands.Add(entry);
                await db.SaveChangesAsync();
                createdIds.Add(entry.Id);
            }

            await TryTrackPunishmentFromCommandAsync(command, server, issuerName, db);

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = issuerName,
                Role = issuerRole,
                Text = $"[{server.ToUpperInvariant()}] Sunucu komutu kuyruğa eklendi: {command}"
            });
            await db.SaveChangesAsync();

            return Results.Ok(new { success = true, ids = createdIds });
        }).RequireAuthorization("SupportOnly");

        app.MapPost("/api/internal/commands/{id:int}/complete", async (int id, HttpRequest req, IConfiguration config, AppDbContext db) =>
        {
            if (!SecurityHelper.IsValidBridgeSecret(req, config))
                return Results.Unauthorized();

            var cmd = await db.PendingCommands.FindAsync(id);
            if (cmd == null) return Results.NotFound();
            cmd.Status = "TAMAMLANDI";
            cmd.ExecutedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            // Bu komutla ilişkili bekleyen mağaza siparişlerinin teslimat durumunu güncelle
            var pendingOrders = await db.Orders
                .Where(o => o.Status == "BEKLİYOR" && o.PendingCommandIdsJson != null)
                .ToListAsync();

            foreach (var order in pendingOrders)
            {
                List<int>? linkedIds = null;
                try { linkedIds = JsonSerializer.Deserialize<List<int>>(order.PendingCommandIdsJson!, JsonOpts); } catch { }
                if (linkedIds == null || !linkedIds.Contains(id)) continue;

                var remaining = await db.PendingCommands
                    .CountAsync(c => linkedIds.Contains(c.Id) && c.Status != "TAMAMLANDI");

                if (remaining == 0)
                {
                    order.Status = "TAMAMLANDI";
                    order.DeliveredAt = DateTime.UtcNow;
                }
            }

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        });

        // --- KASA & KREDİ EMİSYONU (YALNIZCA KURUCU, ATOMİK + CÜZDAN KAYDI) ---
        app.MapPost("/api/admin/treasury", async (TreasuryActionDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var action = (dto.Action ?? "").Trim().ToLowerInvariant();
            if (action != "add" && action != "remove" && action != "set")
                return Results.BadRequest(new { success = false, message = "Geçersiz işlem türü (add, remove, set)." });

            if ((action == "add" || action == "remove") && (dto.Amount <= 0 || dto.Amount > 1_000_000))
                return Results.BadRequest(new { success = false, message = "Geçersiz kredi miktarı." });

            if (action == "set" && (dto.Amount < 0 || dto.Amount > 10_000_000))
                return Results.BadRequest(new { success = false, message = "Geçersiz hedef bakiye." });

            var issuerName = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Kurucu";
            var issuerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var target = (dto.Target ?? "").Trim();

            if (target.Equals("@all", StringComparison.OrdinalIgnoreCase))
            {
                if (action != "add")
                    return Results.BadRequest(new { success = false, message = "@all için yalnızca 'add' işlemi desteklenir." });

                await using var txAll = await db.Database.BeginTransactionAsync();
                await db.Database.ExecuteSqlRawAsync("UPDATE Users SET Balance = Balance + {0}", dto.Amount);
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO WalletTransactions (Username, Type, Amount, BalanceAfter, Description, Counterparty, ReferenceId, CreatedAt) " +
                    "SELECT Username, 'TREASURY', {0}, Balance, {1}, {2}, 'TREASURY-ALL', {3} FROM Users;",
                    dto.Amount, $"Kurucu Genel Etkinlik Ödülü (+{dto.Amount} Kredi)", issuerName, DateTime.UtcNow.ToString("O"));

                db.AuditLogs.Add(new AuditLogEntry
                {
                    Actor = issuerName,
                    Role = issuerRole,
                    Text = $"Kasa: Tüm oyunculara +{dto.Amount} Kredi dağıtıldı."
                });
                await db.SaveChangesAsync();
                await txAll.CommitAsync();

                return Results.Ok(new { success = true, message = $"Tüm oyunculara +{dto.Amount} Kredi dağıtıldı!" });
            }

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == target);
            if (user == null)
                return Results.NotFound(new { success = false, message = "Oyuncu bulunamadı." });

            var previousBalance = user.Balance;
            await using var tx = await db.Database.BeginTransactionAsync();
            if (action == "add")
                await db.Database.ExecuteSqlRawAsync("UPDATE Users SET Balance = Balance + {0} WHERE Id = {1}", dto.Amount, user.Id);
            else if (action == "remove")
                await db.Database.ExecuteSqlRawAsync("UPDATE Users SET Balance = MAX(0, Balance - {0}) WHERE Id = {1}", dto.Amount, user.Id);
            else
                await db.Database.ExecuteSqlRawAsync("UPDATE Users SET Balance = {0} WHERE Id = {1}", dto.Amount, user.Id);

            await db.Entry(user).ReloadAsync();
            var delta = user.Balance - previousBalance;

            db.WalletTransactions.Add(new WalletTransaction
            {
                Username = user.Username,
                Type = "TREASURY",
                Amount = delta,
                BalanceAfter = user.Balance,
                Description = $"Yönetim Kasa İşlemi ({action.ToUpperInvariant()})",
                Counterparty = issuerName,
                CreatedAt = DateTime.UtcNow
            });

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = issuerName,
                Role = issuerRole,
                Text = $"Kasa: {user.Username} hesabına [{action}] {dto.Amount} Kredi uygulandı (Yeni bakiye: {user.Balance} Kredi)."
            });
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return Results.Ok(new { success = true, newBalance = user.Balance, message = $"{user.Username} bakiyesi güncellendi: {user.Balance} Kredi." });
        }).RequireAuthorization("FounderOnly");
    }
}
