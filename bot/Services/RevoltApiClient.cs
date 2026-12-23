using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Models;
using RevoltDiscordBot.Options;

namespace RevoltDiscordBot.Services;

public sealed class RevoltApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _http;
    private readonly BridgeOptions _bridgeOptions;
    private readonly ILogger<RevoltApiClient> _logger;

    public RevoltApiClient(
        HttpClient http,
        IOptions<BridgeOptions> bridgeOptions,
        ILogger<RevoltApiClient> logger)
    {
        _http = http;
        _bridgeOptions = bridgeOptions.Value;
        _logger = logger;
    }

    public async Task<ServerStatusResponse?> GetServerStatusAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync("/api/server-status", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/server-status basarisiz: {StatusCode}", response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<ServerStatusResponse>(JsonOptions, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sunucu durumu cekilirken hata olustu.");
            return null;
        }
    }

    public async Task<PlayerProfileResponse?> GetPlayerStatsAsync(string username, CancellationToken ct = default)
    {
        try
        {
            var encoded = Uri.EscapeDataString(username.Trim());
            using var response = await _http.GetAsync($"/api/player/{encoded}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/player/{Username} basarisiz: {StatusCode}", username, response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<PlayerProfileResponse>(JsonOptions, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Oyuncu istatistikleri cekilirken hata olustu: {Username}", username);
            return null;
        }
    }

    public async Task<UserProfileResponse?> GetUserProfileAsync(string username, CancellationToken ct = default)
    {
        try
        {
            var encoded = Uri.EscapeDataString(username.Trim());
            using var response = await _http.GetAsync($"/api/user/profile/{encoded}", ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/user/profile/{Username} basarisiz: {StatusCode}", username, response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<UserProfileResponse>(JsonOptions, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Kullanici site profili cekilirken hata olustu: {Username}", username);
            return null;
        }
    }

    public async Task<List<ServerLeaderboardEntry>> GetServerLeaderboardAsync(
        string mode = "overall",
        int limit = 10,
        CancellationToken ct = default)
    {
        try
        {
            var encodedMode = Uri.EscapeDataString(mode.Trim().ToLowerInvariant());
            using var response = await _http.GetAsync($"/api/leaderboard/server?mode={encodedMode}&limit={limit}", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/leaderboard/server basarisiz: {StatusCode}", response.StatusCode);
                return [];
            }

            return await response.Content.ReadFromJsonAsync<List<ServerLeaderboardEntry>>(JsonOptions, ct) ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sunucu siralamasi cekilirken hata olustu (mode={Mode}).", mode);
            return [];
        }
    }

    public async Task<List<TrTierLeaderboardEntry>> GetTrTierLeaderboardAsync(
        string mode = "overall",
        int limit = 10,
        CancellationToken ct = default)
    {
        try
        {
            var encodedMode = Uri.EscapeDataString(mode.Trim().ToLowerInvariant());
            using var response = await _http.GetAsync($"/api/leaderboard?mode={encodedMode}", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/leaderboard basarisiz: {StatusCode}", response.StatusCode);
                return [];
            }

            var list = await response.Content.ReadFromJsonAsync<List<TrTierLeaderboardEntry>>(JsonOptions, ct) ?? [];
            return list.Take(limit).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "TRTier siralamasi cekilirken hata olustu (mode={Mode}).", mode);
            return [];
        }
    }

    public async Task<List<MatchLogEntry>> GetMatchLogsAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync("/api/matches/logs", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/matches/logs basarisiz: {StatusCode}", response.StatusCode);
                return [];
            }

            return await response.Content.ReadFromJsonAsync<List<MatchLogEntry>>(JsonOptions, ct) ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "UHC mac loglari cekilirken hata olustu.");
            return [];
        }
    }

    public async Task<List<TournamentSummary>> GetTournamentsAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync("/api/tournaments", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/tournaments basarisiz: {StatusCode}", response.StatusCode);
                return [];
            }

            return await response.Content.ReadFromJsonAsync<List<TournamentSummary>>(JsonOptions, ct) ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Turnuvalar cekilirken hata olustu.");
            return [];
        }
    }

    public async Task<ShopCatalogResponse?> GetShopCatalogAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _http.GetAsync("/api/shop/catalog", ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/shop/catalog basarisiz: {StatusCode}", response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<ShopCatalogResponse>(JsonOptions, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Magaza katalogu cekilirken hata olustu.");
            return null;
        }
    }

    public async Task<List<RecentOrderEntry>?> GetRecentOrdersAsync(
        int? afterId = null,
        int limit = 10,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_bridgeOptions.Secret))
            return null;

        try
        {
            var url = afterId.HasValue
                ? $"/api/internal/discord/recent-orders?afterId={afterId.Value}&limit={limit}"
                : $"/api/internal/discord/recent-orders?limit={limit}";

            using var request = CreateBridgeRequest(HttpMethod.Get, url);
            using var response = await _http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET {Url} basarisiz: {StatusCode}", url, response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<List<RecentOrderEntry>>(JsonOptions, ct) ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Son siparisler cekilirken hata olustu.");
            return null;
        }
    }

    public async Task<(DiscordAccountSummary? Summary, bool NotFound, string? ErrorMessage)> GetAccountSummaryByDiscordIdAsync(
        ulong discordId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_bridgeOptions.Secret))
            return (null, false, "Bot tarafinda Bridge:Secret yapilandirilmamis.");

        try
        {
            using var request = CreateBridgeRequest(HttpMethod.Get, $"/api/internal/discord/user/{discordId}/summary");
            using var response = await _http.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, true, null);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return (null, false, "API kopru kimlik dogrulamasi basarisiz.");

            if (!response.IsSuccessStatusCode)
                return (null, false, $"API yaniti basarisiz ({(int)response.StatusCode}).");

            var summary = await response.Content.ReadFromJsonAsync<DiscordAccountSummary>(JsonOptions, ct);
            return (summary, summary == null, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Hesap ozeti cekilirken hata olustu: {DiscordId}", discordId);
            return (null, false, "API baglantisi sirasinda hata olustu.");
        }
    }

    public async Task<(PlayerRecordResponse? Record, string? ErrorMessage)> GetPlayerRecordAsync(
        string username,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_bridgeOptions.Secret))
            return (null, "Bot tarafinda Bridge:Secret yapilandirilmamis.");

        try
        {
            var encoded = Uri.EscapeDataString(username.Trim());
            using var request = CreateBridgeRequest(HttpMethod.Get, $"/api/admin/players/{encoded}/record");
            using var response = await _http.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.BadRequest)
                return (null, "Gecersiz Minecraft kullanici adi formati (3-16 karakter, harf/rakam/_).");

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogError("GET /api/admin/players/{Username}/record yetki hatasi ({StatusCode}). Bridge:Secret kontrol edin.", username, response.StatusCode);
                return (null, "API kopru kimlik dogrulamasi basarisiz (X-Bridge-Secret uyusmuyor).");
            }

            if (!response.IsSuccessStatusCode)
                return (null, $"API yaniti basarisiz ({(int)response.StatusCode}).");

            var record = await response.Content.ReadFromJsonAsync<PlayerRecordResponse>(JsonOptions, ct);
            return (record, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Oyuncu sicili cekilirken hata olustu: {Username}", username);
            return (null, "API baglantisi sirasinda beklenmeyen bir hata olustu.");
        }
    }

    public async Task<List<LinkedDiscordUser>?> GetLinkedUsersAsync(CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_bridgeOptions.Secret))
        {
            _logger.LogWarning("Bridge:Secret tanimli olmadigi icin rol senkronizasyonu atlandi.");
            return null;
        }

        try
        {
            using var request = CreateBridgeRequest(HttpMethod.Get, "/api/internal/discord/linked-users");
            using var response = await _http.SendAsync(request, ct);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogError("GET /api/internal/discord/linked-users yetki hatasi ({StatusCode}).", response.StatusCode);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("GET /api/internal/discord/linked-users basarisiz: {StatusCode}", response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<List<LinkedDiscordUser>>(JsonOptions, ct) ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Bagli Discord kullanicilari cekilirken hata olustu.");
            return null;
        }
    }

    public async Task<(LinkedDiscordUser? User, bool NotFound, string? ErrorMessage)> GetLinkedUserByDiscordIdAsync(
        ulong discordId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_bridgeOptions.Secret))
            return (null, false, "Bot tarafinda Bridge:Secret yapilandirilmamis.");

        try
        {
            using var request = CreateBridgeRequest(HttpMethod.Get, $"/api/internal/discord/user/{discordId}");
            using var response = await _http.SendAsync(request, ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return (null, true, null);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogError("GET /api/internal/discord/user/{DiscordId} yetki hatasi ({StatusCode}).", discordId, response.StatusCode);
                return (null, false, "API kopru kimlik dogrulamasi basarisiz.");
            }

            if (!response.IsSuccessStatusCode)
                return (null, false, $"API yaniti basarisiz ({(int)response.StatusCode}).");

            var user = await response.Content.ReadFromJsonAsync<LinkedDiscordUser>(JsonOptions, ct);
            return (user, user == null, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Tekil Discord kullanicisi cekilirken hata olustu: {DiscordId}", discordId);
            return (null, false, "API baglantisi sirasinda hata olustu.");
        }
    }

    private HttpRequestMessage CreateBridgeRequest(HttpMethod method, string relativeUri)
    {
        var req = new HttpRequestMessage(method, relativeUri);
        req.Headers.Add("X-Bridge-Secret", _bridgeOptions.Secret);
        return req;
    }
}
