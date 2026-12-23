using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;
using RevoltPvP.Api.Services;

namespace RevoltPvP.Api.Endpoints;

public static class UserSocialEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private static readonly HashSet<string> AllowedKits = new(StringComparer.OrdinalIgnoreCase)
    {
        "uhc", "pot", "nethpot", "sword", "axe", "crystal", "smp", "mace", "spear", "speed"
    };

    private static readonly HashSet<string> AllowedTiers = new(StringComparer.OrdinalIgnoreCase)
    {
        "HT1", "LT1", "HT2", "LT2", "HT3", "LT3", "HT4", "LT4", "HT5", "LT5"
    };

    private static string ComputeHmacSha256Hex(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ComputeHmacSha256Base64(string data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToBase64String(hash);
    }

    private static int MapTlAmountToRdWithBonus(decimal tlAmount)
    {
        var rounded = (int)Math.Floor(tlAmount);
        return rounded switch
        {
            >= 500 => rounded + 100,
            >= 250 => rounded + 35,
            >= 100 => rounded + 10,
            _ => Math.Max(0, rounded)
        };
    }

    public static void MapUserSocialEndpoints(this WebApplication app)
    {
        // --- LİDERLİK & OYUNCU TRTIER + CANLI OYUN İÇİ İSTATİSTİKLER ---
        app.MapGet("/api/leaderboard", async (ILeaderboardService service, string? mode) =>
            Results.Ok(await service.GetLeaderboardAsync(mode)));

        app.MapGet("/api/player/{username}", async (string username, ILeaderboardService service, AppDbContext db) =>
        {
            var cleanUser = username.Trim();
            var player = await service.GetPlayerProfileAsync(cleanUser)
                ?? new PlayerProfileDto { Username = cleanUser, Clan = "[PVP]", Title = "Savaşçı" };

            var localOverrides = await db.LocalTierOverrides
                .AsNoTracking()
                .Where(o => o.Username.ToLower() == cleanUser.ToLower())
                .ToListAsync();

            foreach (var ov in localOverrides)
            {
                player.KitTiers[ov.Kit.ToLower()] = ov.Tier;
                if (!player.PeakTiers.ContainsKey(ov.Kit.ToLower())) player.PeakTiers[ov.Kit.ToLower()] = ov.Tier;
                player.TotalPoints += ov.BonusPoints;
            }

            // Oyun İçi Gerçek İstatistikler (Duel + UHC Köprü Senkronu)
            var stats = await db.PlayerStats
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Username == cleanUser);

            if (stats != null)
            {
                player.IsOnline = stats.IsOnline;
                player.CurrentServer = stats.CurrentServer;
                player.Elo = stats.Elo;
                player.DuelElo = stats.DuelElo;
                player.UhcElo = stats.UhcElo;
                player.Kills = stats.Kills;
                player.Deaths = stats.Deaths;
                player.Wins = stats.Wins;
                player.Losses = stats.Losses;
                player.Killstreak = stats.BestKillstreak;
                player.PlaytimeHours = Math.Round(stats.PlaytimeMinutes / 60.0, 1);
            }

            // Son 10 Karşılaşma Kaydı
            var recentMatches = await db.PlayerMatches
                .AsNoTracking()
                .Where(m => m.Username == cleanUser)
                .OrderByDescending(m => m.PlayedAt)
                .Take(10)
                .ToListAsync();

            if (recentMatches.Count > 0)
            {
                player.RecentMatches = recentMatches.Select(m => new PlayerMatchRecordDto
                {
                    Id = m.MatchCode ?? m.Id.ToString(),
                    Server = m.Server,
                    Mode = m.Mode,
                    Opponent = m.Opponent,
                    Result = m.Result,
                    Score = m.Score,
                    EloChange = m.EloChange,
                    Time = m.PlayedAt.ToLocalTime().ToString("dd MMM HH:mm")
                }).ToList();
            }

            return Results.Ok(player);
        });

        app.MapPut("/api/player/{username}/tier", async (string username, UpdateTierDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var cleanUser = username.Trim();
            var cleanKit = (dto.Kit ?? "").Trim().ToLowerInvariant();
            var cleanTier = (dto.Tier ?? "").Trim().ToUpperInvariant();

            if (!SecurityHelper.IsValidMinecraftUsername(cleanUser))
                return Results.BadRequest(new { success = false, message = "Geçersiz oyuncu adı." });
            if (!AllowedKits.Contains(cleanKit))
                return Results.BadRequest(new { success = false, message = "Geçersiz kit adı." });
            if (!AllowedTiers.Contains(cleanTier))
                return Results.BadRequest(new { success = false, message = "Geçersiz tier derecesi." });
            if (dto.Points < 0 || dto.Points > 10000)
                return Results.BadRequest(new { success = false, message = "Geçersiz puan değeri." });

            var existing = await db.LocalTierOverrides.FirstOrDefaultAsync(o => o.Username.ToLower() == cleanUser.ToLower() && o.Kit == cleanKit);

            if (existing != null)
            {
                existing.Tier = cleanTier;
                existing.BonusPoints = dto.Points;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                db.LocalTierOverrides.Add(new LocalTierOverride
                {
                    Username = cleanUser,
                    Kit = cleanKit,
                    Tier = cleanTier,
                    BonusPoints = dto.Points
                });
            }

            var actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili";
            var role = SecurityHelper.GetAuthenticatedRole(claimsUser);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actor,
                Role = role,
                Text = $"TRTier güncellemesi: {cleanUser} -> {cleanKit.ToUpperInvariant()} {cleanTier} (+{dto.Points} P)."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = $"{cleanUser} oyuncusunun {cleanKit.ToUpper()} derecesi {cleanTier} olarak kaydedildi!" });
        }).RequireAuthorization("StaffOnly");

        // --- KULLANICI PROFİLİ (PII / BAKİYE GİZLİLİKLİ) ---
        app.MapGet("/api/user/profile/{username}", async (string username, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
            if (user == null) return Results.NotFound(new { message = "Kullanıcı bulunamadı." });

            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            var isOwnerOrAdmin =
                (!string.IsNullOrEmpty(callerName) && callerName.Equals(user.Username, StringComparison.OrdinalIgnoreCase)) ||
                SecurityHelper.IsAdminRole(callerRole);

            return Results.Ok(new UserProfileDto
            {
                Username = user.Username,
                Email = isOwnerOrAdmin ? user.Email : string.Empty,
                Role = user.Role,
                Balance = isOwnerOrAdmin ? user.Balance : 0,
                IsMediaPlus = user.IsMediaPlus || user.Role.Equals("Medya+", StringComparison.OrdinalIgnoreCase),
                DiscordId = isOwnerOrAdmin ? user.DiscordId : (string.IsNullOrEmpty(user.DiscordId) ? null : "verified"),
                DiscordTag = user.DiscordTag,
                Bio = user.Bio,
                FavoriteKit = user.FavoriteKit,
                CustomTitle = user.CustomTitle,
                Youtube = user.Youtube,
                Twitch = user.Twitch,
                Tiktok = user.Tiktok,
                GgCount = user.GgCount
            });
        });

        app.MapPut("/api/user/profile/{username}", async (string username, UpdateProfileDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            if (!callerName.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase) && !SecurityHelper.IsAdminRole(callerRole))
                return Results.Forbid();

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
            if (user == null) return Results.NotFound(new { message = "Kullanıcı bulunamadı." });

            var bio = dto.Bio?.Trim();
            if (bio != null && bio.Length > 300)
                return Results.BadRequest(new { success = false, message = "Biyografi en fazla 300 karakter olabilir." });

            user.Bio = bio;
            if (!string.IsNullOrWhiteSpace(dto.FavoriteKit) && AllowedKits.Contains(dto.FavoriteKit.Trim()))
                user.FavoriteKit = dto.FavoriteKit.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(dto.CustomTitle))
                user.CustomTitle = dto.CustomTitle.Trim()[..Math.Min(dto.CustomTitle.Trim().Length, 40)];

            user.Youtube = dto.Youtube?.Trim();
            user.Twitch = dto.Twitch?.Trim();
            if (dto.Tiktok != null) user.Tiktok = dto.Tiktok.Trim();

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Profil güncellendi!" });
        }).RequireAuthorization();

        // --- CÜZDAN & SİPARİŞ GEÇMİŞİ (SAHİBİ VEYA DESTEK/YETKİLİ KADROSU) ---
        app.MapGet("/api/user/wallet-history/{username}", async (string username, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var callerRole = SecurityHelper.GetAuthenticatedRole(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            var cleanTarget = username.Trim();
            var isOwner = callerName.Equals(cleanTarget, StringComparison.OrdinalIgnoreCase);
            var isSupportOrHigher = SecurityHelper.IsStaffRole(callerRole);

            if (!isOwner && !isSupportOrHigher)
                return Results.Forbid();

            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Username == cleanTarget);

            var orders = await db.Orders
                .AsNoTracking()
                .Where(o => o.BuyerUsername == cleanTarget || o.TargetUsername == cleanTarget)
                .OrderByDescending(o => o.CreatedAt)
                .Take(50)
                .Select(o => new
                {
                    id = o.Id,
                    buyerUsername = o.BuyerUsername,
                    targetUsername = o.TargetUsername,
                    itemId = o.ItemId,
                    itemName = o.ItemName,
                    price = o.Price,
                    isGift = o.IsGift,
                    status = o.Status,
                    createdAt = o.CreatedAt,
                    deliveredAt = o.DeliveredAt
                })
                .ToListAsync();

            var transactions = await db.WalletTransactions
                .AsNoTracking()
                .Where(w => w.Username == cleanTarget)
                .OrderByDescending(w => w.CreatedAt)
                .Take(60)
                .Select(w => new
                {
                    id = w.Id,
                    type = w.Type,
                    amount = w.Amount,
                    balanceAfter = w.BalanceAfter,
                    description = w.Description,
                    counterparty = w.Counterparty,
                    referenceId = w.ReferenceId,
                    createdAt = w.CreatedAt
                })
                .ToListAsync();

            return Results.Ok(new
            {
                username = user?.Username ?? cleanTarget,
                balance = user?.Balance ?? 0,
                orders,
                transactions
            });
        }).RequireAuthorization();

        // --- GG / SAYGI OYU ---
        app.MapPost("/api/user/profile/{username}/gg", async (string username, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var sender = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(sender))
                return Results.Unauthorized();

            if (sender.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { success = false, message = "Kendine GG gönderemezsin!" });

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username.Trim());
            if (user == null)
                return Results.NotFound(new { success = false, message = "Bu oyuncu henüz web sistemine kayıtlı değil." });

            await db.Database.ExecuteSqlRawAsync(
                "CREATE TABLE IF NOT EXISTS GgVotes (Sender TEXT NOT NULL, Target TEXT NOT NULL, UNIQUE(Sender, Target));");

            await using var tx = await db.Database.BeginTransactionAsync();
            var inserted = await db.Database.ExecuteSqlRawAsync(
                "INSERT OR IGNORE INTO GgVotes (Sender, Target) VALUES ({0}, {1});",
                sender.ToLowerInvariant(), user.Username.ToLowerInvariant());

            if (inserted == 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = "Bu oyuncuya zaten GG gönderdin!" });
            }

            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Users SET GgCount = GgCount + 1 WHERE Id = {0};", user.Id);
            await tx.CommitAsync();

            await db.Entry(user).ReloadAsync();
            return Results.Ok(new { success = true, ggCount = user.GgCount });
        }).RequireAuthorization().RequireRateLimiting("write");

        // --- OYUNCU DUVARI ---
        app.MapGet("/api/user/wall/{username}", async (string username, AppDbContext db) =>
        {
            var posts = await db.WallPosts
                .Where(w => w.TargetUsername.ToLower() == username.Trim().ToLower())
                .OrderByDescending(w => w.CreatedAt)
                .Take(30)
                .Select(w => new
                {
                    id = w.Id,
                    author = w.AuthorUsername,
                    text = w.Text,
                    time = w.CreatedAt.ToString("dd MMM HH:mm")
                })
                .ToListAsync();
            return Results.Ok(posts);
        });

        app.MapPost("/api/user/wall/{username}", async (string username, WallPost dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var author = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(author))
                return Results.Unauthorized();

            var text = (dto.Text ?? "").Trim();
            if (string.IsNullOrWhiteSpace(text) || text.Length > 120)
                return Results.BadRequest(new { success = false, message = "Yorum 1 ile 120 karakter arasında olmalıdır." });

            var target = username.Trim();

            var alreadyPosted = await db.WallPosts.AnyAsync(w =>
                w.TargetUsername.ToLower() == target.ToLower() &&
                w.AuthorUsername.ToLower() == author.ToLower());

            if (alreadyPosted)
                return Results.BadRequest(new { success = false, message = "Bu oyuncunun duvarına zaten 1 kez yorum bıraktın! Mevcut yorumunu düzenleyebilirsin." });

            db.WallPosts.Add(new WallPost
            {
                TargetUsername = target,
                AuthorUsername = author,
                Text = text,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization().RequireRateLimiting("write");

        app.MapPut("/api/user/wall/{id:int}", async (int id, JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName))
                return Results.Unauthorized();

            var post = await db.WallPosts.FindAsync(id);
            if (post == null)
                return Results.NotFound(new { success = false, message = "Yorum bulunamadı." });

            if (!post.AuthorUsername.Equals(callerName, StringComparison.OrdinalIgnoreCase) &&
                !SecurityHelper.IsModOrHigher(SecurityHelper.GetAuthenticatedRole(claimsUser)))
                return Results.Forbid();

            var newText = body.TryGetProperty("text", out var tP) ? tP.GetString()?.Trim() ?? "" : "";
            if (string.IsNullOrWhiteSpace(newText) || newText.Length > 120)
                return Results.BadRequest(new { success = false, message = "Yorum 1 ile 120 karakter arasında olmalıdır." });

            post.Text = newText;
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Yorumun güncellendi!" });
        }).RequireAuthorization();

        app.MapPost("/api/user/wall/{id:int}/report", async (int id, JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var reporter = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(reporter))
                return Results.Unauthorized();

            var post = await db.WallPosts.FindAsync(id);
            if (post == null)
                return Results.NotFound(new { success = false, message = "Yorum bulunamadı." });

            if (post.AuthorUsername.Equals(reporter, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { success = false, message = "Kendi yorumunu şikayet edemezsin." });

            var reason = body.TryGetProperty("reason", out var reP) && !string.IsNullOrWhiteSpace(reP.GetString())
                ? reP.GetString()!.Trim()
                : "Uygunsuz içerik";

            await db.Database.ExecuteSqlRawAsync(
                "CREATE TABLE IF NOT EXISTS WallReports (WallPostId INTEGER NOT NULL, Reporter TEXT NOT NULL, Reason TEXT NOT NULL, CreatedAt TEXT NOT NULL, UNIQUE(WallPostId, Reporter));");

            var inserted = await db.Database.ExecuteSqlRawAsync(
                "INSERT OR IGNORE INTO WallReports (WallPostId, Reporter, Reason, CreatedAt) VALUES ({0}, {1}, {2}, {3});",
                id, reporter.ToLowerInvariant(), reason, DateTime.UtcNow.ToString("O"));

            if (inserted == 0)
                return Results.BadRequest(new { success = false, message = "Bu yorumu zaten bildirdin!" });

            var reportMsg = $"[Duvar Şikayeti] Profil: {post.TargetUsername} | Yazan: {post.AuthorUsername} | Yorum (#{post.Id}): \"{post.Text}\" | Sebep: {reason}";
            var firstMsg = new List<TicketMessageItemDto>
            {
                new() { Sender = reporter, Role = "Oyuncu", IsStaff = false, Text = reportMsg, Time = DateTime.Now.ToString("HH:mm") }
            };

            db.Tickets.Add(new Ticket
            {
                Username = reporter,
                Category = "Şikayet",
                Title = $"Duvar Yorumu Şikayeti (#{post.Id} - {post.AuthorUsername})",
                Message = reportMsg,
                Status = "Açık",
                MessagesJson = JsonSerializer.Serialize(firstMsg),
                CreatedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Şikayetin yetkililere iletildi. Teşekkürler!" });
        }).RequireAuthorization().RequireRateLimiting("write");

        // --- ARKADAŞLIK SİSTEMİ ---
        app.MapGet("/api/friends/{username}", async (string username, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var u = username.Trim().ToLower();
            var accepted = await db.Friendships
                .Where(f => (f.Requester.ToLower() == u || f.Addressee.ToLower() == u) && f.Status == "Accepted")
                .ToListAsync();

            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            var isOwner = !string.IsNullOrEmpty(callerName) && callerName.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase);

            var incoming = isOwner
                ? await db.Friendships.Where(f => f.Addressee.ToLower() == u && f.Status == "Pending").Select(f => f.Requester).ToListAsync()
                : new List<string>();

            var hasPendingFromCaller = !isOwner && !string.IsNullOrEmpty(callerName) &&
                await db.Friendships.AnyAsync(f =>
                    f.Requester.ToLower() == callerName.ToLower() &&
                    f.Addressee.ToLower() == u &&
                    f.Status == "Pending");

            return Results.Ok(new
            {
                friends = accepted.Select(f => f.Requester.ToLower() == u ? f.Addressee : f.Requester).ToList(),
                incoming = isOwner ? incoming : (hasPendingFromCaller ? new List<string> { callerName! } : new List<string>())
            });
        });

        app.MapPost("/api/friends/request", async (FriendRequestDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var from = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(from)) return Results.Unauthorized();

            var to = (dto.To ?? "").Trim();
            if (string.IsNullOrWhiteSpace(to))
                return Results.BadRequest(new { success = false, message = "Hedef oyuncu adı zorunludur." });

            if (from.Equals(to, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { success = false, message = "Kendine arkadaşlık isteği gönderemezsin!" });

            var targetUser = await db.Users.FirstOrDefaultAsync(u => u.Username == to);
            if (targetUser == null)
                return Results.NotFound(new { success = false, message = "Bu kullanıcı adı sistemde bulunamadı." });

            var fLow = from.ToLower();
            var tLow = targetUser.Username.ToLower();
            var exists = await db.Friendships.AnyAsync(f =>
                (f.Requester.ToLower() == fLow && f.Addressee.ToLower() == tLow) ||
                (f.Requester.ToLower() == tLow && f.Addressee.ToLower() == fLow));

            if (exists)
                return Results.BadRequest(new { success = false, message = "Bu oyuncuyla zaten arkadaşsınız veya bekleyen bir isteğiniz var." });

            db.Friendships.Add(new Friendship { Requester = from, Addressee = targetUser.Username, Status = "Pending" });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Arkadaşlık isteği gönderildi!" });
        }).RequireAuthorization().RequireRateLimiting("write");

        app.MapPost("/api/friends/respond", async (JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            var from = body.TryGetProperty("from", out var fP) ? fP.GetString()?.Trim().ToLower() ?? "" : "";
            var accept = body.TryGetProperty("accept", out var aP) && aP.GetBoolean();

            var toLower = callerName.ToLower();
            var req = await db.Friendships.FirstOrDefaultAsync(f =>
                f.Requester.ToLower() == from && f.Addressee.ToLower() == toLower && f.Status == "Pending");
            if (req == null) return Results.NotFound(new { success = false, message = "İstek bulunamadı." });

            if (accept) req.Status = "Accepted";
            else db.Friendships.Remove(req);

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization();

        app.MapDelete("/api/friends/{userA}/{userB}", async (string userA, string userB, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            if (!callerName.Equals(userA.Trim(), StringComparison.OrdinalIgnoreCase) &&
                !callerName.Equals(userB.Trim(), StringComparison.OrdinalIgnoreCase))
                return Results.Forbid();

            var a = userA.Trim().ToLower();
            var b = userB.Trim().ToLower();
            var rel = await db.Friendships.FirstOrDefaultAsync(f =>
                (f.Requester.ToLower() == a && f.Addressee.ToLower() == b) ||
                (f.Requester.ToLower() == b && f.Addressee.ToLower() == a));
            if (rel == null) return Results.NotFound(new { success = false, message = "Arkadaşlık kaydı bulunamadı." });

            db.Friendships.Remove(rel);
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Arkadaşlıktan çıkarıldı." });
        }).RequireAuthorization();

        // --- CÜZDAN TRANSFERİ (JWT + ATOMİK TRANSACTION + WALLET LEDGER) ---
        app.MapPost("/api/wallet/transfer", async (TransferRdDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var fromName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(fromName)) return Results.Unauthorized();

            var toName = (dto.To ?? "").Trim();
            if (dto.Amount <= 0 || dto.Amount > 1_000_000)
                return Results.BadRequest(new { success = false, message = "Geçersiz transfer miktarı." });

            if (fromName.Equals(toName, StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { success = false, message = "Kendinize kredi gönderemezsiniz." });

            var sender = await db.Users.FirstOrDefaultAsync(u => u.Username == fromName);
            var receiver = await db.Users.FirstOrDefaultAsync(u => u.Username == toName);
            if (sender == null || receiver == null)
                return Results.NotFound(new { success = false, message = "Oyuncu bulunamadı." });

            await using var tx = await db.Database.BeginTransactionAsync();
            var deducted = await db.Database.ExecuteSqlRawAsync(
                "UPDATE Users SET Balance = Balance - {0} WHERE Id = {1} AND Balance >= {0};",
                dto.Amount, sender.Id);

            if (deducted == 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = "Yetersiz bakiye!" });
            }

            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Users SET Balance = Balance + {0} WHERE Id = {1};",
                dto.Amount, receiver.Id);

            await db.Entry(sender).ReloadAsync();
            await db.Entry(receiver).ReloadAsync();

            var now = DateTime.UtcNow;
            db.WalletTransactions.Add(new WalletTransaction
            {
                Username = sender.Username,
                Type = "TRANSFER_OUT",
                Amount = -dto.Amount,
                BalanceAfter = sender.Balance,
                Description = $"{receiver.Username} oyuncusuna kredi transferi",
                Counterparty = receiver.Username,
                CreatedAt = now
            });
            db.WalletTransactions.Add(new WalletTransaction
            {
                Username = receiver.Username,
                Type = "TRANSFER_IN",
                Amount = dto.Amount,
                BalanceAfter = receiver.Balance,
                Description = $"{sender.Username} oyuncusundan gelen kredi transferi",
                Counterparty = sender.Username,
                CreatedAt = now
            });

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return Results.Ok(new
            {
                success = true,
                newBalance = sender.Balance,
                message = $"{receiver.Username} oyuncusuna {dto.Amount} Kredi gönderildi!"
            });
        }).RequireAuthorization().RequireRateLimiting("write");

        // --- MAĞAZA KATALOĞU ---
        app.MapGet("/api/shop/catalog", () => Results.Ok(ShopCatalogService.GetPublicCatalog()));

        // --- MARKET SATIN ALMA & HEDİYE (+ CREATOR KODU OTOMATİK KOMİSYON) ---
        app.MapPost("/api/market/quick-buy", async (QuickBuyDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var buyerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(buyerName)) return Results.Unauthorized();

            var catalogItem = ShopCatalogService.FindItem(dto.ItemId, dto.ItemName);
            if (catalogItem == null)
                return Results.BadRequest(new { success = false, message = "Geçersiz mağaza ürünü!" });

            var buyer = await db.Users.FirstOrDefaultAsync(u => u.Username == buyerName);
            if (buyer == null)
                return Results.NotFound(new { success = false, message = "Kullanıcı bulunamadı." });

            var isGift = dto.IsGift && !string.IsNullOrWhiteSpace(dto.TargetUsername) &&
                         !dto.TargetUsername.Trim().Equals(buyer.Username, StringComparison.OrdinalIgnoreCase);

            var deliveryPlayer = isGift ? dto.TargetUsername!.Trim() : buyer.Username;
            if (!SecurityHelper.IsValidMinecraftUsername(deliveryPlayer))
                return Results.BadRequest(new { success = false, message = "Geçersiz hedef Minecraft kullanıcı adı! (3-16 karakter, harf/rakam/_)" });

            await using var tx = await db.Database.BeginTransactionAsync();
            var deducted = await db.Database.ExecuteSqlRawAsync(
                "UPDATE Users SET Balance = Balance - {0} WHERE Id = {1} AND Balance >= {0};",
                catalogItem.CreditPrice, buyer.Id);

            if (deducted == 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = $"Yetersiz bakiye! ({catalogItem.CreditPrice} Kredi gerekiyor)" });
            }

            var protectedRoles = new[] { "kurucu", "koordinatör", "koordinator", "yönetici", "yonetici", "gardiyan" };
            var recipientUser = isGift
                ? await db.Users.FirstOrDefaultAsync(u => u.Username == deliveryPlayer)
                : buyer;

            if (recipientUser != null &&
                !string.IsNullOrWhiteSpace(catalogItem.GrantRole) &&
                !protectedRoles.Contains((recipientUser.Role ?? "").Trim().ToLowerInvariant()))
            {
                recipientUser.Role = catalogItem.GrantRole;
                if (catalogItem.GrantRole.Equals("Medya+", StringComparison.OrdinalIgnoreCase))
                    recipientUser.IsMediaPlus = true;
            }

            var pendingCmdEntities = new List<PendingCommand>();
            if (!string.IsNullOrWhiteSpace(catalogItem.ServerCommand))
            {
                var cmd = catalogItem.ServerCommand.Replace("{player}", deliveryPlayer);
                foreach (var srv in SecurityHelper.ResolveTargetServers(catalogItem.TargetServer))
                {
                    var pending = new PendingCommand
                    {
                        Command = cmd,
                        Server = srv,
                        IssuedBy = isGift ? $"MarketHediye:{buyer.Username}" : "MarketOtomasyon",
                        Status = "BEKLİYOR"
                    };
                    db.PendingCommands.Add(pending);
                    pendingCmdEntities.Add(pending);
                }
            }

            await db.SaveChangesAsync(); // PendingCommand Id'lerini al
            await db.Entry(buyer).ReloadAsync();

            var cmdIds = pendingCmdEntities.Select(c => c.Id).ToList();
            var order = new OrderRecord
            {
                BuyerUsername = buyer.Username,
                TargetUsername = deliveryPlayer,
                ItemId = catalogItem.Id,
                ItemName = catalogItem.Name,
                Price = catalogItem.CreditPrice,
                IsGift = isGift,
                Status = cmdIds.Count > 0 ? "BEKLİYOR" : "TAMAMLANDI",
                PendingCommandIdsJson = cmdIds.Count > 0 ? JsonSerializer.Serialize(cmdIds) : null,
                CreatedAt = DateTime.UtcNow,
                DeliveredAt = cmdIds.Count == 0 ? DateTime.UtcNow : null
            };
            db.Orders.Add(order);
            await db.SaveChangesAsync();

            db.WalletTransactions.Add(new WalletTransaction
            {
                Username = buyer.Username,
                Type = isGift ? "GIFT_SENT" : "PURCHASE",
                Amount = -catalogItem.CreditPrice,
                BalanceAfter = buyer.Balance,
                Description = isGift
                    ? $"Hediye: {catalogItem.Name} -> {deliveryPlayer}"
                    : $"Mağaza: {catalogItem.Name}",
                Counterparty = isGift ? deliveryPlayer : null,
                ReferenceId = $"ORDER-{order.Id}",
                CreatedAt = DateTime.UtcNow
            });

            // CREATOR KODU OTOMATİK KOMİSYON AKTARIMI
            string? supportedCreator = null;
            var cleanCreatorCode = (dto.CreatorCode ?? "").Trim().ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(cleanCreatorCode))
            {
                var cc = await db.CreatorCodes.FirstOrDefaultAsync(c => c.Code == cleanCreatorCode && c.IsActive);
                if (cc != null && !cc.OwnerUsername.Equals(buyer.Username, StringComparison.OrdinalIgnoreCase))
                {
                    var commissionRd = Math.Max(1, (int)Math.Round(catalogItem.CreditPrice * (cc.CommissionPercent / 100.0)));
                    var creatorUser = await db.Users.FirstOrDefaultAsync(u => u.Username == cc.OwnerUsername);
                    if (creatorUser != null)
                    {
                        await db.Database.ExecuteSqlRawAsync(
                            "UPDATE Users SET Balance = Balance + {0} WHERE Id = {1};",
                            commissionRd, creatorUser.Id);
                        await db.Entry(creatorUser).ReloadAsync();

                        cc.TotalUses += 1;
                        cc.TotalEarnedRd += commissionRd;
                        supportedCreator = cc.OwnerUsername;

                        db.WalletTransactions.Add(new WalletTransaction
                        {
                            Username = creatorUser.Username,
                            Type = "CREATOR_COMMISSION",
                            Amount = commissionRd,
                            BalanceAfter = creatorUser.Balance,
                            Description = $"Creator Kodu ({cc.Code}) komisyonu: {buyer.Username} -> {catalogItem.Name}",
                            Counterparty = buyer.Username,
                            ReferenceId = $"ORDER-{order.Id}",
                            CreatedAt = DateTime.UtcNow
                        });
                    }
                }
            }

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = buyer.Username,
                Role = buyer.Role,
                Text = isGift
                    ? $"Market Hediye (#{order.Id}): {catalogItem.Name} ({catalogItem.CreditPrice} Kredi) -> {deliveryPlayer}"
                    : $"Market Satın Alma (#{order.Id}): {catalogItem.Name} ({catalogItem.CreditPrice} Kredi)" + (supportedCreator != null ? $" [Creator: {cleanCreatorCode}]" : "")
            });

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            var responseMsg = isGift
                ? $"\"{catalogItem.Name}\" başarıyla {deliveryPlayer} adlı oyuncuya hediye edildi! (Sipariş #{order.Id})"
                : $"\"{catalogItem.Name}\" başarıyla aktif edildi! (Sipariş #{order.Id})";
            if (supportedCreator != null)
                responseMsg += $" • {supportedCreator} desteklendi!";

            return Results.Ok(new
            {
                success = true,
                orderId = order.Id,
                message = responseMsg,
                newBalance = buyer.Balance,
                newRole = buyer.Role
            });
        }).RequireAuthorization().RequireRateLimiting("write");

        // --- E-PİN / PROMOSYON KODU BOZDURMA (ATOMİK TRANSACTION + WALLET LEDGER) ---
        app.MapPost("/api/shop/redeem", async (RedeemCodeDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName)) return Results.Unauthorized();

            var cleanCode = (dto.Code ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(cleanCode))
                return Results.BadRequest(new { success = false, message = "Lütfen geçerli bir kod girin." });

            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == callerName);
            if (user == null) return Results.NotFound(new { success = false, message = "Kullanıcı bulunamadı." });

            await db.Database.ExecuteSqlRawAsync(
                "CREATE TABLE IF NOT EXISTS PromoCodeRedemptions (PromoCodeId INTEGER NOT NULL, Username TEXT NOT NULL, RedeemedAt TEXT NOT NULL, UNIQUE(PromoCodeId, Username));");

            await using var tx = await db.Database.BeginTransactionAsync();

            var promo = await db.PromoCodes.FirstOrDefaultAsync(p => p.Code == cleanCode);
            if (promo == null || promo.RdAmount <= 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = "Geçersiz veya kullanım limiti dolmuş kod." });
            }

            var usedBy = JsonSerializer.Deserialize<List<string>>(promo.UsedByUsersJson, JsonOpts) ?? new();
            if (usedBy.Any(u => u.Equals(user.Username, StringComparison.OrdinalIgnoreCase)))
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = "Bu kodu zaten kullandınız!" });
            }

            var insertedRedemption = await db.Database.ExecuteSqlRawAsync(
                "INSERT OR IGNORE INTO PromoCodeRedemptions (PromoCodeId, Username, RedeemedAt) VALUES ({0}, {1}, {2});",
                promo.Id, user.Username.ToLowerInvariant(), DateTime.UtcNow.ToString("O"));

            if (insertedRedemption == 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = "Bu kodu zaten kullandınız!" });
            }

            var incremented = await db.Database.ExecuteSqlRawAsync(
                "UPDATE PromoCodes SET CurrentUses = CurrentUses + 1 WHERE Id = {0} AND CurrentUses < MaxUses;",
                promo.Id);

            if (incremented == 0)
            {
                await tx.RollbackAsync();
                return Results.BadRequest(new { success = false, message = "Geçersiz veya kullanım limiti dolmuş kod." });
            }

            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Users SET Balance = Balance + {0} WHERE Id = {1};",
                promo.RdAmount, user.Id);

            await db.Entry(user).ReloadAsync();

            db.WalletTransactions.Add(new WalletTransaction
            {
                Username = user.Username,
                Type = "REDEEM",
                Amount = promo.RdAmount,
                BalanceAfter = user.Balance,
                Description = $"E-Pin / Kupon Kullanımı ({promo.Code})",
                ReferenceId = promo.Code,
                CreatedAt = DateTime.UtcNow
            });

            usedBy.Add(user.Username);
            promo.UsedByUsersJson = JsonSerializer.Serialize(usedBy);
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return Results.Ok(new
            {
                success = true,
                message = $"Tebrikler! {promo.RewardLabel} hesabınıza eklendi.",
                newBalance = user.Balance
            });
        }).RequireAuthorization().RequireRateLimiting("write");

        // --- SHOPIER OTOMATİK BAKİYE TESLİMAT WEBHOOK'U (HMAC İMZA + IDEMPOTENT) ---
        app.MapPost("/api/webhooks/shopier", async (HttpRequest req, IConfiguration config, AppDbContext db) =>
        {
            var shopierSecret = config["Shopier:ApiSecret"] ?? config["Shopier:WebhookSecret"];
            var shopierOsbUsername = config["Shopier:OsbUsername"] ?? "";
            if (string.IsNullOrWhiteSpace(shopierSecret))
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

            string orderId = "";
            string targetUsername = "";
            int rdAmount = 0;

            if (req.HasFormContentType)
            {
                var form = await req.ReadFormAsync();
                var resBase64 = form["res"].ToString();
                var hash = form["hash"].ToString();

                // Shopier OSB (res + hash) doğrulaması
                if (!string.IsNullOrWhiteSpace(resBase64) && !string.IsNullOrWhiteSpace(hash))
                {
                    var expectedHash = ComputeHmacSha256Hex(resBase64 + shopierOsbUsername, shopierSecret);
                    var expectedAltHash = ComputeHmacSha256Hex(resBase64, shopierSecret);
                    if (!SecurityHelper.FixedTimeStringEquals(hash.ToLowerInvariant(), expectedHash) &&
                        !SecurityHelper.FixedTimeStringEquals(hash.ToLowerInvariant(), expectedAltHash))
                        return Results.Unauthorized();

                    var decodedJson = Encoding.UTF8.GetString(Convert.FromBase64String(resBase64));
                    using var doc = JsonDocument.Parse(decodedJson);
                    var root = doc.RootElement;

                    orderId = root.TryGetProperty("orderid", out var oidP) ? oidP.ToString().Trim() : "";
                    targetUsername = root.TryGetProperty("customernote", out var noteP)
                        ? (noteP.GetString() ?? "").Trim()
                        : (root.TryGetProperty("username", out var uP) ? (uP.GetString() ?? "").Trim() : "");

                    if (root.TryGetProperty("price", out var prP) && decimal.TryParse(prP.ToString().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var priceVal))
                        rdAmount = MapTlAmountToRdWithBonus(priceVal);
                }
                else
                {
                    // Shopier Callback Form Alanları
                    var randomNr = form["random_nr"].ToString();
                    var platformOrderId = form["platform_order_id"].ToString().Trim();
                    var signature = form["signature"].ToString();
                    var status = form["status"].ToString().Trim().ToLowerInvariant();

                    if (string.IsNullOrWhiteSpace(platformOrderId) || string.IsNullOrWhiteSpace(signature))
                        return Results.BadRequest(new { success = false, message = "Eksik Shopier parametreleri." });

                    var expectedSig = ComputeHmacSha256Base64(randomNr + platformOrderId, shopierSecret);
                    if (!SecurityHelper.FixedTimeStringEquals(signature, expectedSig))
                        return Results.Unauthorized();

                    if (status != "success")
                        return Results.Ok(new { success = true, ignored = true });

                    orderId = platformOrderId;
                    targetUsername = form["buyer_note"].ToString().Trim();
                    if (string.IsNullOrWhiteSpace(targetUsername)) targetUsername = form["username"].ToString().Trim();

                    if (decimal.TryParse(form["total_order_value"].ToString().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var totalVal))
                        rdAmount = MapTlAmountToRdWithBonus(totalVal);
                }
            }
            else
            {
                using var reader = new StreamReader(req.Body);
                var rawBody = await reader.ReadToEndAsync();

                var headerSig = req.Headers["X-Shopier-Signature"].ToString().Trim();
                var headerSecret = req.Headers["X-Shopier-Secret"].ToString().Trim();

                var sigValid = !string.IsNullOrWhiteSpace(headerSig) &&
                               SecurityHelper.FixedTimeStringEquals(headerSig.ToLowerInvariant(), ComputeHmacSha256Hex(rawBody, shopierSecret));
                var secretValid = !string.IsNullOrWhiteSpace(headerSecret) &&
                                  SecurityHelper.FixedTimeStringEquals(headerSecret, shopierSecret);

                if (!sigValid && !secretValid)
                    return Results.Unauthorized();

                using var doc = JsonDocument.Parse(rawBody);
                var root = doc.RootElement;
                orderId = root.TryGetProperty("orderId", out var oidP) ? oidP.ToString().Trim() : "";
                targetUsername = root.TryGetProperty("username", out var uP) ? (uP.GetString() ?? "").Trim() : "";

                if (root.TryGetProperty("rdAmount", out var rdP) && rdP.TryGetInt32(out var rdVal))
                    rdAmount = rdVal;
                else if (root.TryGetProperty("amount", out var amP) && decimal.TryParse(amP.ToString().Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tlVal))
                    rdAmount = MapTlAmountToRdWithBonus(tlVal);
            }

            if (string.IsNullOrWhiteSpace(orderId) || !SecurityHelper.IsValidMinecraftUsername(targetUsername) || rdAmount <= 0 || rdAmount > 100_000)
                return Results.BadRequest(new { success = false, message = "Geçersiz Shopier sipariş verisi." });

            var refId = $"SHOPIER-{orderId}";
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == targetUsername);
            if (user == null)
                return Results.NotFound(new { success = false, message = $"Kullanıcı bulunamadı: {targetUsername}" });

            await using var tx = await db.Database.BeginTransactionAsync();

            var alreadyProcessed = await db.WalletTransactions.AnyAsync(w => w.ReferenceId == refId);
            if (alreadyProcessed)
            {
                await tx.RollbackAsync();
                return Results.Ok(new { success = true, duplicate = true, message = "Sipariş daha önce işlenmiş." });
            }

            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Users SET Balance = Balance + {0} WHERE Id = {1};",
                rdAmount, user.Id);
            await db.Entry(user).ReloadAsync();

            db.WalletTransactions.Add(new WalletTransaction
            {
                Username = user.Username,
                Type = "SHOPIER",
                Amount = rdAmount,
                BalanceAfter = user.Balance,
                Description = $"Shopier Otomatik Kredi Yükleme (#{orderId})",
                ReferenceId = refId,
                CreatedAt = DateTime.UtcNow
            });

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = "ShopierWebhook",
                Role = "Sistem",
                Text = $"Shopier #{orderId}: {user.Username} hesabına otomatik +{rdAmount} Kredi yüklendi."
            });

            await db.SaveChangesAsync();
            await tx.CommitAsync();

            return Results.Ok(new { success = true, username = user.Username, creditedRd = rdAmount, newBalance = user.Balance });
        });
    }
}
