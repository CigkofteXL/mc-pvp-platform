using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RevoltPvP.Api.Data;
using RevoltPvP.Api.DTOs;
using RevoltPvP.Api.Models;
using RevoltPvP.Api.Services;

namespace RevoltPvP.Api.Endpoints;

public static class ContentEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private static async Task EnsureBracketsTableAsync(AppDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS TournamentBrackets (SlugId TEXT PRIMARY KEY, BracketJson TEXT NOT NULL);");
    }

    private static async Task<Dictionary<string, string>> LoadAllBracketsAsync(AppDbContext db)
    {
        await EnsureBracketsTableAsync(db);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT SlugId, BracketJson FROM TournamentBrackets;";
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                map[reader.GetString(0)] = reader.GetString(1);
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }
        return map;
    }

    public static void MapContentEndpoints(this WebApplication app)
    {
        // --- HABERLER (GET, POST, PUT, DELETE + AUDIT LOG) ---
        app.MapGet("/api/news", async (AppDbContext db) =>
        {
            var news = await db.News
                .OrderByDescending(n => n.IsPinned)
                .ThenByDescending(n => n.Id)
                .Select(n => new
                {
                    id = n.Id, title = n.Title, summary = n.Summary, category = n.Category,
                    author = n.Author, authorRole = n.AuthorRole, source = n.Source,
                    date = n.Date, isPinned = n.IsPinned, prizePool = n.PrizePool, actionUrl = n.ActionUrl
                }).ToListAsync();
            return Results.Ok(news);
        });

        app.MapPost("/api/news", async (NewsArticle dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Summary))
                return Results.BadRequest(new { success = false, message = "Başlık ve içerik zorunludur." });

            if (dto.IsPinned)
            {
                await db.News.Where(n => n.IsPinned).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsPinned, false));
            }

            var actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? dto.Author;
            var role = SecurityHelper.GetAuthenticatedRole(claimsUser);

            dto.Author = actor;
            dto.AuthorRole = role;
            dto.Date = string.IsNullOrWhiteSpace(dto.Date) ? DateTime.Now.ToString("dd MMMM yyyy") : dto.Date;
            dto.CreatedAt = DateTime.UtcNow;
            db.News.Add(dto);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = actor,
                Role = role,
                Text = $"Yeni duyuru yayınlandı: \"{dto.Title}\" [{dto.Category}]."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, id = dto.Id });
        }).RequireAuthorization("AdminOnly");

        app.MapPut("/api/news/{id:int}", async (int id, NewsArticle dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var existing = await db.News.FindAsync(id);
            if (existing == null) return Results.NotFound(new { success = false, message = "Haber bulunamadı." });

            if (dto.IsPinned && !existing.IsPinned)
            {
                await db.News.Where(n => n.IsPinned && n.Id != id).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsPinned, false));
            }

            existing.Title = dto.Title;
            existing.Summary = dto.Summary;
            existing.Category = dto.Category;
            existing.Source = dto.Source;
            existing.PrizePool = dto.PrizePool;
            existing.IsPinned = dto.IsPinned;
            existing.ActionUrl = dto.ActionUrl;

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Duyuru güncellendi (#{id}): \"{existing.Title}\"."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization("AdminOnly");

        app.MapDelete("/api/news/{id:int}", async (int id, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var existing = await db.News.FindAsync(id);
            if (existing == null) return Results.NotFound();
            var title = existing.Title;
            db.News.Remove(existing);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Duyuru silindi (#{id}): \"{title}\"."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization("AdminOnly");

        // --- MAÇ LOGLARI (GET, POST, PUT, DELETE) ---
        app.MapGet("/api/matches/logs", async (AppDbContext db) =>
        {
            var rows = await db.MatchLogs.OrderByDescending(m => m.CreatedAt).Take(20).ToListAsync();
            var formatted = rows.Select(m => new
            {
                id = m.MatchCode, mode = m.Mode,
                scenarios = JsonSerializer.Deserialize<List<string>>(m.ScenariosJson, JsonOpts) ?? new() { "CutClean" },
                date = m.Date, duration = m.Duration, totalPlayers = m.TotalPlayers,
                winner = m.Winner, winnerAvatar = m.WinnerAvatar ?? m.Winner, winnerKills = m.WinnerKills,
                topKiller = string.IsNullOrWhiteSpace(m.TopKiller) ? $"{m.Winner} ({m.WinnerKills} Kill)" : m.TopKiller,
                logs = JsonSerializer.Deserialize<List<string>>(m.LogsJson, JsonOpts) ?? new()
            });
            return Results.Ok(formatted);
        });

        app.MapPost("/api/matches/logs", async (HttpContext ctx, JsonElement body, IConfiguration config, AppDbContext db) =>
        {
            var isBridge = SecurityHelper.IsValidBridgeSecret(ctx.Request, config);
            var isAdminJwt = SecurityHelper.IsAdminRole(SecurityHelper.GetAuthenticatedRole(ctx.User));

            if (!isBridge && !isAdminJwt)
                return Results.Unauthorized();

            var code = body.TryGetProperty("id", out var idP) ? idP.GetString() ?? "UHC-NEW" : "UHC-NEW";
            var mode = body.TryGetProperty("mode", out var mP) && !string.IsNullOrWhiteSpace(mP.GetString()) ? mP.GetString()! : "Solo UHC";
            var winner = body.TryGetProperty("winner", out var wP) ? wP.GetString() ?? "Oyuncu" : "Oyuncu";
            var kills = body.TryGetProperty("winnerKills", out var kP) ? kP.GetInt32() : 0;
            var duration = body.TryGetProperty("duration", out var durP) && !string.IsNullOrWhiteSpace(durP.GetString()) ? durP.GetString()! : "36 dk";
            var totalPlayers = body.TryGetProperty("totalPlayers", out var tpP) ? tpP.GetInt32() : 0;
            var scenariosJson = body.TryGetProperty("scenarios", out var scP) ? scP.GetRawText() : "[\"CutClean\"]";
            var logsArr = body.TryGetProperty("logs", out var lP) ? lP.GetRawText() : "[]";

            db.MatchLogs.Add(new MatchLog
            {
                MatchCode = code,
                Mode = mode,
                ScenariosJson = scenariosJson,
                Date = DateTime.Now.ToString("dd MMMM yyyy • HH:mm"),
                Duration = duration,
                TotalPlayers = totalPlayers,
                Winner = winner,
                WinnerAvatar = winner,
                WinnerKills = kills,
                TopKiller = $"{winner} ({kills} Kill)",
                LogsJson = logsArr,
                CreatedAt = DateTime.UtcNow
            });

            if (isAdminJwt)
            {
                db.AuditLogs.Add(new AuditLogEntry
                {
                    Actor = SecurityHelper.GetAuthenticatedUsername(ctx.User) ?? "Admin",
                    Role = SecurityHelper.GetAuthenticatedRole(ctx.User),
                    Text = $"UHC maç logu eklendi: {code} (Şampiyon: {winner})."
                });
            }

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        });

        app.MapPut("/api/matches/logs/{code}", async (string code, JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var existing = await db.MatchLogs.FirstOrDefaultAsync(m => m.MatchCode.ToLower() == code.ToLower());
            if (existing == null) return Results.NotFound();

            if (body.TryGetProperty("id", out var idP) && !string.IsNullOrWhiteSpace(idP.GetString())) existing.MatchCode = idP.GetString()!;
            if (body.TryGetProperty("winner", out var wP)) { existing.Winner = wP.GetString() ?? existing.Winner; existing.WinnerAvatar = existing.Winner; }
            if (body.TryGetProperty("winnerKills", out var kP)) existing.WinnerKills = kP.GetInt32();
            if (body.TryGetProperty("logs", out var lP)) existing.LogsJson = lP.GetRawText();
            existing.TopKiller = $"{existing.Winner} ({existing.WinnerKills} Kill)";

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Maç logu güncellendi: {existing.MatchCode}."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization("AdminOnly");

        app.MapDelete("/api/matches/logs/{code}", async (string code, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var existing = await db.MatchLogs.FirstOrDefaultAsync(m => m.MatchCode.ToLower() == code.ToLower());
            if (existing == null) return Results.NotFound();
            db.MatchLogs.Remove(existing);
            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Admin",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Maç logu silindi: {existing.MatchCode}."
            });
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true });
        }).RequireAuthorization("AdminOnly");

        // --- TURNUVALAR: LİSTELEME, OLUŞTURMA, DÜZENLEME, SİLME, DQ & CANLI BRAKET MOTORU ---
        app.MapGet("/api/tournaments", async (AppDbContext db) =>
        {
            var rows = await db.Tournaments.OrderByDescending(t => t.CreatedAt).ToListAsync();
            var brackets = await LoadAllBracketsAsync(db);

            return Results.Ok(rows.Select(t =>
            {
                var parts = JsonSerializer.Deserialize<List<TournamentParticipantDto>>(t.ParticipantsJson, JsonOpts) ?? new();
                object? customRounds = null;
                if (brackets.TryGetValue(t.SlugId, out var brkJson) && !string.IsNullOrWhiteSpace(brkJson))
                {
                    try { customRounds = JsonSerializer.Deserialize<JsonElement>(brkJson); } catch { }
                }

                return new
                {
                    id = t.SlugId, title = t.Title, description = t.Description, prizePool = t.PrizePool,
                    sponsor = t.Sponsor, modeLabel = t.ModeLabel, teamSize = t.TeamSize, bracketSize = t.BracketSize,
                    registeredCount = parts.Count, status = t.Status, date = t.Date, participants = parts,
                    customRounds
                };
            }));
        });

        app.MapPost("/api/tournaments", async (JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var slug = body.TryGetProperty("id", out var idP) ? idP.GetString() ?? $"tour-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}" : $"tour-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            var title = body.TryGetProperty("title", out var tP) ? tP.GetString() ?? "MC PvP Turnuvası" : "MC PvP Turnuvası";
            var modeLabel = body.TryGetProperty("modeLabel", out var mP) ? mP.GetString() ?? "3v3 Trio" : "3v3 Trio";
            var bracketSize = body.TryGetProperty("bracketSize", out var bsP) ? bsP.GetInt32() : 16;

            db.Tournaments.Add(new TournamentEntity
            {
                SlugId = slug,
                Title = title,
                Description = body.TryGetProperty("description", out var dP) ? dP.GetString() ?? "" : "",
                PrizePool = body.TryGetProperty("prizePool", out var pP) ? pP.GetString() ?? "1.000 ₺" : "1.000 ₺",
                Sponsor = body.TryGetProperty("sponsor", out var sP) ? sP.GetString() ?? "Yönetim" : "Yönetim",
                ModeLabel = modeLabel,
                TeamSize = body.TryGetProperty("teamSize", out var tsP) ? tsP.GetInt32() : 3,
                BracketSize = bracketSize,
                Status = "Kayıtlar Açık",
                Date = body.TryGetProperty("date", out var dtP) ? dtP.GetString() ?? "Yakında" : "Yakında",
                ParticipantsJson = "[]"
            });

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Yeni turnuva oluşturuldu: \"{title}\" ({modeLabel} • {bracketSize} Slot)."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, id = slug });
        }).RequireAuthorization("StaffOnly");

        // --- TURNUVA DÜZENLEME (PUT /api/tournaments/{slugId}) ---
        app.MapPut("/api/tournaments/{slugId}", async (string slugId, UpdateTournamentDto dto, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var tour = await db.Tournaments.FirstOrDefaultAsync(t => t.SlugId == slugId);
            if (tour == null) return Results.NotFound(new { success = false, message = "Turnuva bulunamadı." });

            if (!string.IsNullOrWhiteSpace(dto.Title)) tour.Title = dto.Title.Trim();
            if (dto.Description != null) tour.Description = dto.Description.Trim();
            if (!string.IsNullOrWhiteSpace(dto.PrizePool)) tour.PrizePool = dto.PrizePool.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Sponsor)) tour.Sponsor = dto.Sponsor.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Date)) tour.Date = dto.Date.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Status)) tour.Status = dto.Status.Trim();
            if (dto.BracketSize.HasValue && new[] { 4, 8, 16, 32 }.Contains(dto.BracketSize.Value))
                tour.BracketSize = dto.BracketSize.Value;

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Turnuva güncellendi ({tour.SlugId}): \"{tour.Title}\"."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Turnuva bilgileri güncellendi!" });
        }).RequireAuthorization("StaffOnly");

        // --- TURNUVA SİLME (DELETE /api/tournaments/{slugId}) ---
        app.MapDelete("/api/tournaments/{slugId}", async (string slugId, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var tour = await db.Tournaments.FirstOrDefaultAsync(t => t.SlugId == slugId);
            if (tour == null) return Results.NotFound(new { success = false, message = "Turnuva bulunamadı." });

            var title = tour.Title;
            await EnsureBracketsTableAsync(db);
            await db.Database.ExecuteSqlRawAsync("DELETE FROM TournamentBrackets WHERE SlugId = {0};", tour.SlugId);
            db.Tournaments.Remove(tour);

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Turnuva silindi ({slugId}): \"{title}\"."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Turnuva ve braketi kalıcı olarak silindi!" });
        }).RequireAuthorization("StaffOnly");

        // --- TURNUVA KATILIMCI ÇIKARMA / DİSKALİFİYE (DQ) ---
        app.MapDelete("/api/tournaments/{slugId}/participants/{teamName}", async (string slugId, string teamName, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var tour = await db.Tournaments.FirstOrDefaultAsync(t => t.SlugId == slugId);
            if (tour == null) return Results.NotFound(new { success = false, message = "Turnuva bulunamadı." });

            var cleanTeam = Uri.UnescapeDataString(teamName).Trim();
            var list = JsonSerializer.Deserialize<List<TournamentParticipantDto>>(tour.ParticipantsJson, JsonOpts) ?? new();
            var removed = list.RemoveAll(p => p.Name.Equals(cleanTeam, StringComparison.OrdinalIgnoreCase));

            if (removed == 0)
                return Results.NotFound(new { success = false, message = "Takım/oyuncu bu turnuvada bulunamadı." });

            tour.ParticipantsJson = JsonSerializer.Serialize(list);

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Turnuva DQ ({tour.Title}): \"{cleanTeam}\" kadrodan çıkarıldı."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, registeredCount = list.Count, message = $"\"{cleanTeam}\" turnuvadan diskalifiye edildi (DQ)!" });
        }).RequireAuthorization("StaffOnly");

        // --- TURNUVA KAYIT ---
        app.MapPost("/api/tournaments/{slugId}/register", async (string slugId, TournamentParticipantDto participant, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var callerName = SecurityHelper.GetAuthenticatedUsername(claimsUser);
            if (string.IsNullOrWhiteSpace(callerName))
                return Results.Unauthorized();

            var isStaff = SecurityHelper.IsStaffRole(SecurityHelper.GetAuthenticatedRole(claimsUser));

            var tour = await db.Tournaments.FirstOrDefaultAsync(t => t.SlugId == slugId);
            if (tour == null) return Results.NotFound(new { success = false, message = "Turnuva bulunamadı." });

            if (tour.Status == "Tamamlandı")
                return Results.BadRequest(new { success = false, message = "Bu turnuva tamamlandı!" });

            var cleanMembers = (participant.Members ?? new List<string>())
                .Select(m => m.Trim())
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (cleanMembers.Count != tour.TeamSize)
                return Results.BadRequest(new { success = false, message = $"Bu turnuva için tam olarak {tour.TeamSize} farklı oyuncu nicki girmelisiniz." });

            if (cleanMembers.Any(m => !SecurityHelper.IsValidMinecraftUsername(m)))
                return Results.BadRequest(new { success = false, message = "Kadroda geçersiz Minecraft kullanıcı adı bulunuyor." });

            if (!isStaff && !cleanMembers.Any(m => m.Equals(callerName, StringComparison.OrdinalIgnoreCase)))
                return Results.BadRequest(new { success = false, message = "Kayıt yaptıracağınız kadroda kendi Minecraft kullanıcı adınız yer almalıdır." });

            var cleanTeamName = tour.TeamSize == 1
                ? cleanMembers[0]
                : (participant.Name ?? "").Trim();

            if (string.IsNullOrWhiteSpace(cleanTeamName) || cleanTeamName.Length > 32)
                return Results.BadRequest(new { success = false, message = "Takım adı 1 ile 32 karakter arasında olmalıdır." });

            var list = JsonSerializer.Deserialize<List<TournamentParticipantDto>>(tour.ParticipantsJson, JsonOpts) ?? new();
            if (list.Count >= tour.BracketSize)
                return Results.BadRequest(new { success = false, message = "Turnuva kontenjanı dolmuştur!" });

            if (list.Any(p => p.Name.Equals(cleanTeamName, StringComparison.OrdinalIgnoreCase)))
                return Results.BadRequest(new { success = false, message = "Bu takım veya oyuncu zaten kayıtlı!" });

            var alreadyRegisteredPlayer = list
                .SelectMany(p => p.Members ?? new List<string>())
                .FirstOrDefault(existingMember => cleanMembers.Any(m => m.Equals(existingMember, StringComparison.OrdinalIgnoreCase)));

            if (alreadyRegisteredPlayer != null)
                return Results.BadRequest(new { success = false, message = $"{alreadyRegisteredPlayer} oyuncusu bu turnuvada zaten başka bir takımda kayıtlı!" });

            list.Add(new TournamentParticipantDto
            {
                Name = cleanTeamName,
                Members = cleanMembers,
                Score = "-",
                IsWinner = false,
                IsBye = false
            });

            tour.ParticipantsJson = JsonSerializer.Serialize(list);
            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, registeredCount = list.Count });
        }).RequireAuthorization().RequireRateLimiting("write");

        app.MapPut("/api/tournaments/{slugId}/bracket", async (string slugId, JsonElement body, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var tour = await db.Tournaments.FirstOrDefaultAsync(t => t.SlugId == slugId);
            if (tour == null) return Results.NotFound(new { success = false, message = "Turnuva bulunamadı." });

            if (body.TryGetProperty("status", out var stP) && !string.IsNullOrWhiteSpace(stP.GetString()))
                tour.Status = stP.GetString()!.Trim();

            if (body.TryGetProperty("customRounds", out var brkP))
            {
                await EnsureBracketsTableAsync(db);
                var rawJson = brkP.GetRawText();
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO TournamentBrackets (SlugId, BracketJson) VALUES ({0}, {1}) ON CONFLICT(SlugId) DO UPDATE SET BracketJson = excluded.BracketJson;",
                    tour.SlugId, rawJson);
            }

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Turnuva braketi güncellendi ({tour.Title} • Durum: {tour.Status})."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, status = tour.Status, message = "Braket ve skorlar veritabanına kaydedildi!" });
        }).RequireAuthorization("StaffOnly");

        app.MapDelete("/api/tournaments/{slugId}/bracket", async (string slugId, ClaimsPrincipal claimsUser, AppDbContext db) =>
        {
            var tour = await db.Tournaments.FirstOrDefaultAsync(t => t.SlugId == slugId);
            if (tour == null) return Results.NotFound(new { success = false, message = "Turnuva bulunamadı." });

            await EnsureBracketsTableAsync(db);
            await db.Database.ExecuteSqlRawAsync("DELETE FROM TournamentBrackets WHERE SlugId = {0};", tour.SlugId);
            tour.Status = "Kayıtlar Açık";

            db.AuditLogs.Add(new AuditLogEntry
            {
                Actor = SecurityHelper.GetAuthenticatedUsername(claimsUser) ?? "Yetkili",
                Role = SecurityHelper.GetAuthenticatedRole(claimsUser),
                Text = $"Turnuva braketi sıfırlandı: \"{tour.Title}\"."
            });

            await db.SaveChangesAsync();
            return Results.Ok(new { success = true, message = "Braket sıfırlandı!" });
        }).RequireAuthorization("StaffOnly");
    }
}
