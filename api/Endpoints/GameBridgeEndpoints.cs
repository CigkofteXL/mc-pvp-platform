using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;
using RevoltPvP.Api.Services;

namespace RevoltPvP.Api.Endpoints;

public static class GameBridgeEndpoints
{
    public static void MapGameBridgeEndpoints(this WebApplication app)
    {
        // --- CANLI SUNUCU DURUMU (DUEL + UHC — 30 SANİYE ÖNBELLEKLİ) ---
        app.MapGet("/api/server-status", async (IServerStatusService statusService) =>
        {
            var status = await statusService.GetStatusAsync();
            return Results.Ok(status);
        });

        // --- MİNECRAFT EKLENTİSİ HEARTBEAT (BRIDGE SECRET VEYA ADMIN JWT) ---
        app.MapPost("/api/internal/server-status/heartbeat", async (
            HttpContext ctx,
            ServerHeartbeatDto dto,
            IConfiguration config,
            IServerStatusService statusService,
            AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            statusService.RecordHeartbeat(dto);

            // Eklenti çevrimiçi oyuncu listesini gönderdiyse PlayerStats.IsOnline durumunu güncelle
            if (dto.OnlineUsernames != null)
            {
                var srv = (dto.Server ?? "duel").Trim().ToLowerInvariant();
                var now = DateTime.UtcNow;
                var onlineSet = new HashSet<string>(
                    dto.OnlineUsernames.Where(SecurityHelper.IsValidMinecraftUsername).Select(u => u.Trim()),
                    StringComparer.OrdinalIgnoreCase);

                var currentOnServer = await db.PlayerStats
                    .Where(s => s.CurrentServer == srv && s.IsOnline)
                    .ToListAsync();

                foreach (var st in currentOnServer)
                {
                    if (!onlineSet.Contains(st.Username))
                    {
                        st.IsOnline = false;
                        st.UpdatedAt = now;
                    }
                }

                if (onlineSet.Count > 0)
                {
                    var matchingStats = await db.PlayerStats
                        .Where(s => onlineSet.Contains(s.Username))
                        .ToListAsync();

                    foreach (var st in matchingStats)
                    {
                        st.IsOnline = true;
                        st.CurrentServer = srv;
                        st.LastSeenAt = now;
                        st.UpdatedAt = now;
                    }
                }

                await db.SaveChangesAsync();
            }

            return Results.Ok(new { success = true, server = (dto.Server ?? "duel").Trim().ToLowerInvariant(), recordedAt = DateTime.UtcNow });
        });

        // --- OYUN İÇİ İSTATİSTİK & SON MAÇLAR SENKRONU (BRIDGE SECRET VEYA ADMIN JWT) ---
        app.MapPost("/api/internal/stats/sync", async (
            HttpContext ctx,
            StatsSyncPayloadDto payload,
            IConfiguration config,
            AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var defaultServer = string.IsNullOrWhiteSpace(payload.Server) ? "all" : payload.Server.Trim().ToLowerInvariant();
            var playerItems = new List<StatsSyncPlayerDto>();

            if (payload.Players != null && payload.Players.Count > 0)
            {
                playerItems.AddRange(payload.Players);
            }
            else if (!string.IsNullOrWhiteSpace(payload.Username))
            {
                playerItems.Add(new StatsSyncPlayerDto
                {
                    Username = payload.Username,
                    Mode = payload.Mode ?? "set",
                    Server = defaultServer,
                    Elo = payload.Elo,
                    Kills = payload.Kills,
                    Deaths = payload.Deaths,
                    Wins = payload.Wins,
                    Losses = payload.Losses,
                    BestKillstreak = payload.BestKillstreak,
                    PlaytimeMinutes = payload.PlaytimeMinutes,
                    IsOnline = payload.IsOnline,
                    CurrentServer = defaultServer == "all" ? null : defaultServer
                });
            }

            var syncedPlayers = 0;
            var syncedMatches = 0;
            var now = DateTime.UtcNow;

            foreach (var item in playerItems.Take(200))
            {
                var cleanUser = (item.Username ?? "").Trim();
                if (!SecurityHelper.IsValidMinecraftUsername(cleanUser)) continue;

                var stats = await db.PlayerStats.FirstOrDefaultAsync(s => s.Username == cleanUser);
                if (stats == null)
                {
                    stats = new PlayerStats
                    {
                        Username = cleanUser,
                        LastSeenAt = now,
                        UpdatedAt = now
                    };
                    db.PlayerStats.Add(stats);
                }

                var isIncrement = string.Equals(item.Mode?.Trim(), "increment", StringComparison.OrdinalIgnoreCase);
                var srv = (item.Server ?? defaultServer).Trim().ToLowerInvariant();

                if (isIncrement)
                {
                    if (item.Elo.HasValue) stats.Elo = Math.Max(0, stats.Elo + item.Elo.Value);
                    if (item.Kills.HasValue) stats.Kills = Math.Max(0, stats.Kills + item.Kills.Value);
                    if (item.Deaths.HasValue) stats.Deaths = Math.Max(0, stats.Deaths + item.Deaths.Value);
                    if (item.Wins.HasValue) stats.Wins = Math.Max(0, stats.Wins + item.Wins.Value);
                    if (item.Losses.HasValue) stats.Losses = Math.Max(0, stats.Losses + item.Losses.Value);
                    if (item.BestKillstreak.HasValue) stats.BestKillstreak = Math.Max(stats.BestKillstreak, item.BestKillstreak.Value);
                    if (item.PlaytimeMinutes.HasValue) stats.PlaytimeMinutes = Math.Max(0, stats.PlaytimeMinutes + item.PlaytimeMinutes.Value);

                    if (srv == "duel")
                    {
                        if (item.DuelElo.HasValue || item.Elo.HasValue) stats.DuelElo = Math.Max(0, stats.DuelElo + (item.DuelElo ?? item.Elo ?? 0));
                        if (item.DuelKills.HasValue || item.Kills.HasValue) stats.DuelKills = Math.Max(0, stats.DuelKills + (item.DuelKills ?? item.Kills ?? 0));
                        if (item.DuelDeaths.HasValue || item.Deaths.HasValue) stats.DuelDeaths = Math.Max(0, stats.DuelDeaths + (item.DuelDeaths ?? item.Deaths ?? 0));
                        if (item.DuelWins.HasValue || item.Wins.HasValue) stats.DuelWins = Math.Max(0, stats.DuelWins + (item.DuelWins ?? item.Wins ?? 0));
                        if (item.DuelLosses.HasValue || item.Losses.HasValue) stats.DuelLosses = Math.Max(0, stats.DuelLosses + (item.DuelLosses ?? item.Losses ?? 0));
                    }
                    else if (srv == "uhc")
                    {
                        if (item.UhcElo.HasValue || item.Elo.HasValue) stats.UhcElo = Math.Max(0, stats.UhcElo + (item.UhcElo ?? item.Elo ?? 0));
                        if (item.UhcKills.HasValue || item.Kills.HasValue) stats.UhcKills = Math.Max(0, stats.UhcKills + (item.UhcKills ?? item.Kills ?? 0));
                        if (item.UhcDeaths.HasValue || item.Deaths.HasValue) stats.UhcDeaths = Math.Max(0, stats.UhcDeaths + (item.UhcDeaths ?? item.Deaths ?? 0));
                        if (item.UhcWins.HasValue || item.Wins.HasValue) stats.UhcWins = Math.Max(0, stats.UhcWins + (item.UhcWins ?? item.Wins ?? 0));
                        if (item.UhcLosses.HasValue || item.Losses.HasValue) stats.UhcLosses = Math.Max(0, stats.UhcLosses + (item.UhcLosses ?? item.Losses ?? 0));
                    }
                }
                else
                {
                    if (item.DuelElo.HasValue) stats.DuelElo = Math.Max(0, item.DuelElo.Value);
                    if (item.DuelKills.HasValue) stats.DuelKills = Math.Max(0, item.DuelKills.Value);
                    if (item.DuelDeaths.HasValue) stats.DuelDeaths = Math.Max(0, item.DuelDeaths.Value);
                    if (item.DuelWins.HasValue) stats.DuelWins = Math.Max(0, item.DuelWins.Value);
                    if (item.DuelLosses.HasValue) stats.DuelLosses = Math.Max(0, item.DuelLosses.Value);

                    if (item.UhcElo.HasValue) stats.UhcElo = Math.Max(0, item.UhcElo.Value);
                    if (item.UhcKills.HasValue) stats.UhcKills = Math.Max(0, item.UhcKills.Value);
                    if (item.UhcDeaths.HasValue) stats.UhcDeaths = Math.Max(0, item.UhcDeaths.Value);
                    if (item.UhcWins.HasValue) stats.UhcWins = Math.Max(0, item.UhcWins.Value);
                    if (item.UhcLosses.HasValue) stats.UhcLosses = Math.Max(0, item.UhcLosses.Value);

                    // Eğer eklenti sadece server="duel" veya server="uhc" + düz alanlarla snapshot attıysa mod alanlarına yaz ve toplamı hesapla
                    if (srv == "duel" && !item.DuelKills.HasValue && !item.DuelWins.HasValue)
                    {
                        if (item.Elo.HasValue) stats.DuelElo = Math.Max(0, item.Elo.Value);
                        if (item.Kills.HasValue) stats.DuelKills = Math.Max(0, item.Kills.Value);
                        if (item.Deaths.HasValue) stats.DuelDeaths = Math.Max(0, item.Deaths.Value);
                        if (item.Wins.HasValue) stats.DuelWins = Math.Max(0, item.Wins.Value);
                        if (item.Losses.HasValue) stats.DuelLosses = Math.Max(0, item.Losses.Value);

                        stats.Kills = stats.DuelKills + stats.UhcKills;
                        stats.Deaths = stats.DuelDeaths + stats.UhcDeaths;
                        stats.Wins = stats.DuelWins + stats.UhcWins;
                        stats.Losses = stats.DuelLosses + stats.UhcLosses;
                        stats.Elo = (stats.DuelElo + stats.UhcElo) / 2;
                    }
                    else if (srv == "uhc" && !item.UhcKills.HasValue && !item.UhcWins.HasValue)
                    {
                        if (item.Elo.HasValue) stats.UhcElo = Math.Max(0, item.Elo.Value);
                        if (item.Kills.HasValue) stats.UhcKills = Math.Max(0, item.Kills.Value);
                        if (item.Deaths.HasValue) stats.UhcDeaths = Math.Max(0, item.Deaths.Value);
                        if (item.Wins.HasValue) stats.UhcWins = Math.Max(0, item.Wins.Value);
                        if (item.Losses.HasValue) stats.UhcLosses = Math.Max(0, item.Losses.Value);

                        stats.Kills = stats.DuelKills + stats.UhcKills;
                        stats.Deaths = stats.DuelDeaths + stats.UhcDeaths;
                        stats.Wins = stats.DuelWins + stats.UhcWins;
                        stats.Losses = stats.DuelLosses + stats.UhcLosses;
                        stats.Elo = (stats.DuelElo + stats.UhcElo) / 2;
                    }
                    else
                    {
                        if (item.Elo.HasValue) stats.Elo = Math.Max(0, item.Elo.Value);
                        if (item.Kills.HasValue) stats.Kills = Math.Max(0, item.Kills.Value);
                        if (item.Deaths.HasValue) stats.Deaths = Math.Max(0, item.Deaths.Value);
                        if (item.Wins.HasValue) stats.Wins = Math.Max(0, item.Wins.Value);
                        if (item.Losses.HasValue) stats.Losses = Math.Max(0, item.Losses.Value);
                    }

                    if (item.BestKillstreak.HasValue) stats.BestKillstreak = Math.Max(stats.BestKillstreak, item.BestKillstreak.Value);
                    if (item.PlaytimeMinutes.HasValue) stats.PlaytimeMinutes = Math.Max(0, item.PlaytimeMinutes.Value);
                }

                if (item.IsOnline.HasValue) stats.IsOnline = item.IsOnline.Value;
                if (!string.IsNullOrWhiteSpace(item.CurrentServer)) stats.CurrentServer = item.CurrentServer.Trim().ToLowerInvariant();
                stats.LastSeenAt = now;
                stats.UpdatedAt = now;
                syncedPlayers++;
            }

            if (payload.Matches != null && payload.Matches.Count > 0)
            {
                foreach (var m in payload.Matches.Take(100))
                {
                    var cleanUser = (m.Username ?? "").Trim();
                    if (!SecurityHelper.IsValidMinecraftUsername(cleanUser)) continue;

                    db.PlayerMatches.Add(new PlayerMatchRecord
                    {
                        MatchCode = string.IsNullOrWhiteSpace(m.MatchCode) ? null : m.MatchCode.Trim(),
                        Username = cleanUser,
                        Server = string.IsNullOrWhiteSpace(m.Server) ? (defaultServer == "all" ? "duel" : defaultServer) : m.Server.Trim().ToLowerInvariant(),
                        Mode = string.IsNullOrWhiteSpace(m.Mode) ? "1v1 Arena" : m.Mode.Trim(),
                        Opponent = string.IsNullOrWhiteSpace(m.Opponent) ? "Rakip" : m.Opponent.Trim(),
                        Result = string.IsNullOrWhiteSpace(m.Result) ? "GALİBİYET" : m.Result.Trim().ToUpperInvariant(),
                        Score = string.IsNullOrWhiteSpace(m.Score) ? "-" : m.Score.Trim(),
                        EloChange = string.IsNullOrWhiteSpace(m.EloChange) ? null : m.EloChange.Trim(),
                        PlayedAt = m.PlayedAt ?? now
                    });
                    syncedMatches++;
                }
            }

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, syncedPlayers, syncedMatches });
        });

        // --- DISCORD BOT KÖPRÜSÜ: BAĞLI KULLANICILAR & ROL EŞLEME (BRIDGE SECRET VEYA ADMIN JWT) ---
        app.MapGet("/api/internal/discord/linked-users", async (HttpContext ctx, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var users = await db.Users
                .AsNoTracking()
                .Where(u => u.DiscordId != null && u.DiscordId != "")
                .Select(u => new
                {
                    username = u.Username,
                    discordId = u.DiscordId,
                    discordTag = u.DiscordTag,
                    role = u.Role,
                    isMediaPlus = u.IsMediaPlus || u.Role == "Medya+"
                })
                .ToListAsync();

            return Results.Ok(users);
        });

        app.MapGet("/api/internal/discord/user/{discordId}", async (HttpContext ctx, string discordId, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var cleanId = discordId.Trim();
            if (string.IsNullOrWhiteSpace(cleanId))
                return Results.BadRequest(new { success = false, message = "Geçersiz Discord ID." });

            var user = await db.Users
                .AsNoTracking()
                .Where(u => u.DiscordId == cleanId)
                .Select(u => new
                {
                    username = u.Username,
                    discordId = u.DiscordId,
                    discordTag = u.DiscordTag,
                    role = u.Role,
                    isMediaPlus = u.IsMediaPlus || u.Role == "Medya+"
                })
                .FirstOrDefaultAsync();

            if (user == null)
                return Results.NotFound(new { success = false, message = "Bu Discord hesabına bağlı bir site hesabı bulunamadı." });

            return Results.Ok(user);
        });

        // --- DISCORD BOT KÖPRÜSÜ (V2): KİŞİSEL HESAP & SİPARİŞ ÖZETİ (/hesabim) ---
        app.MapGet("/api/internal/discord/user/{discordId}/summary", async (HttpContext ctx, string discordId, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var cleanId = discordId.Trim();
            if (string.IsNullOrWhiteSpace(cleanId))
                return Results.BadRequest(new { success = false, message = "Geçersiz Discord ID." });

            var user = await db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.DiscordId == cleanId);

            if (user == null)
                return Results.NotFound(new { success = false, message = "Bu Discord hesabına bağlı bir site hesabı bulunamadı." });

            var recentOrders = await db.Orders
                .AsNoTracking()
                .Where(o => o.BuyerUsername == user.Username || o.TargetUsername == user.Username)
                .OrderByDescending(o => o.Id)
                .Take(3)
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
                    createdAt = o.CreatedAt
                })
                .ToListAsync();

            return Results.Ok(new
            {
                username = user.Username,
                discordId = user.DiscordId,
                role = user.Role,
                isMediaPlus = user.IsMediaPlus || user.Role == "Medya+",
                balance = user.Balance,
                favoriteKit = user.FavoriteKit,
                ggCount = user.GgCount,
                recentOrders
            });
        });

        // --- DISCORD BOT KÖPRÜSÜ (V2): CANLI MAĞAZA & HEDİYE AKIŞI ---
        app.MapGet("/api/internal/discord/recent-orders", async (HttpContext ctx, IConfiguration config, AppDbContext db, int? afterId, int? limit) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));
            if (!isBridge && !isAdminJwt) return Results.Unauthorized();

            var take = Math.Clamp(limit ?? 10, 1, 25);
            var query = db.Orders.AsNoTracking().AsQueryable();

            if (afterId.HasValue && afterId.Value > 0)
            {
                var rows = await query
                    .Where(o => o.Id > afterId.Value)
                    .OrderBy(o => o.Id)
                    .Take(take)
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
                        createdAt = o.CreatedAt
                    })
                    .ToListAsync();

                return Results.Ok(rows);
            }

            var latest = await query
                .OrderByDescending(o => o.Id)
                .Take(take)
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
                    createdAt = o.CreatedAt
                })
                .ToListAsync();

            return Results.Ok(latest);
        });

        // --- RESMİ SUNUCU LİDERLİK TABLOSU (OVERALL / DUEL / UHC) ---
        app.MapGet("/api/leaderboard/server", async (AppDbContext db, string? mode, string? sort, string? q, int? limit) =>
        {
            var cleanMode = (mode ?? "overall").Trim().ToLowerInvariant();
            var cleanSort = (sort ?? "elo").Trim().ToLowerInvariant();
            var take = Math.Clamp(limit ?? 100, 1, 200);

            var statsQuery = db.PlayerStats.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim().ToLower();
                statsQuery = statsQuery.Where(s => s.Username.ToLower().Contains(term));
            }

            // Moda göre yalnızca ilgili modda oynayan veya genel verisi olan oyuncuları sırala
            IOrderedQueryable<PlayerStats> ordered = (cleanMode, cleanSort) switch
            {
                ("duel", "wins") => statsQuery.OrderByDescending(s => s.DuelWins).ThenByDescending(s => s.DuelElo),
                ("duel", "kills") => statsQuery.OrderByDescending(s => s.DuelKills).ThenByDescending(s => s.DuelElo),
                ("duel", _) => statsQuery.OrderByDescending(s => s.DuelElo).ThenByDescending(s => s.DuelWins),

                ("uhc", "wins") => statsQuery.OrderByDescending(s => s.UhcWins).ThenByDescending(s => s.UhcElo),
                ("uhc", "kills") => statsQuery.OrderByDescending(s => s.UhcKills).ThenByDescending(s => s.UhcElo),
                ("uhc", _) => statsQuery.OrderByDescending(s => s.UhcElo).ThenByDescending(s => s.UhcWins),

                (_, "wins") => statsQuery.OrderByDescending(s => s.Wins).ThenByDescending(s => s.Elo),
                (_, "kills") => statsQuery.OrderByDescending(s => s.Kills).ThenByDescending(s => s.Elo),
                _ => statsQuery.OrderByDescending(s => s.Elo).ThenByDescending(s => s.Wins)
            };

            var rows = await ordered.Take(take).ToListAsync();
            var usernames = rows.Select(r => r.Username).ToList();

            var userMetaMap = await db.Users
                .AsNoTracking()
                .Where(u => usernames.Contains(u.Username))
                .Select(u => new { u.Username, u.Role, u.FavoriteKit })
                .ToDictionaryAsync(u => u.Username, StringComparer.OrdinalIgnoreCase);

            var result = rows.Select((s, index) =>
            {
                var elo = cleanMode == "duel" ? s.DuelElo : cleanMode == "uhc" ? s.UhcElo : s.Elo;
                var kills = cleanMode == "duel" ? s.DuelKills : cleanMode == "uhc" ? s.UhcKills : s.Kills;
                var deaths = cleanMode == "duel" ? s.DuelDeaths : cleanMode == "uhc" ? s.UhcDeaths : s.Deaths;
                var wins = cleanMode == "duel" ? s.DuelWins : cleanMode == "uhc" ? s.UhcWins : s.Wins;
                var losses = cleanMode == "duel" ? s.DuelLosses : cleanMode == "uhc" ? s.UhcLosses : s.Losses;
                var totalMatches = wins + losses;
                var winRate = totalMatches > 0 ? (int)Math.Round((wins * 100.0) / totalMatches) : 0;
                var kd = Math.Round(kills / (double)Math.Max(1, deaths), 2);

                userMetaMap.TryGetValue(s.Username, out var meta);

                return new
                {
                    rank = index + 1,
                    username = s.Username,
                    role = meta?.Role ?? "Oyuncu",
                    favoriteKit = meta?.FavoriteKit,
                    elo,
                    kills,
                    deaths,
                    kd,
                    wins,
                    losses,
                    winRate,
                    bestKillstreak = s.BestKillstreak,
                    playtimeHours = Math.Round(s.PlaytimeMinutes / 60.0, 1),
                    isOnline = s.IsOnline,
                    currentServer = s.CurrentServer
                };
            }).ToList();

            return Results.Ok(result);
        });
    }
}
