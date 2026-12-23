using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using RevoltPvP.Api.DTOs;

namespace RevoltPvP.Api.Services;

public interface ILeaderboardService
{
    Task<List<FormattedLeaderboardItem>> GetLeaderboardAsync(string? mode = null);
    Task<PlayerProfileDto?> GetPlayerProfileAsync(string username);
}

public class TrTierLeaderboardService : ILeaderboardService
{
    private const string CacheKey = "trtier_overall_ranking_v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;

    public TrTierLeaderboardService(HttpClient httpClient, IMemoryCache cache)
    {
        _httpClient = httpClient;
        _cache = cache;
        if (!_httpClient.DefaultRequestHeaders.Contains("User-Agent"))
        {
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64)");
        }
    }

    private async Task<List<TrTierPlayer>> FetchRankingCachedAsync()
    {
        if (_cache.TryGetValue(CacheKey, out List<TrTierPlayer>? cached) && cached != null)
            return cached;

        try
        {
            using var response = await _httpClient.GetAsync("https://trtier.com/api/overall-ranking");
            if (!response.IsSuccessStatusCode) return new List<TrTierPlayer>();

            var json = await response.Content.ReadAsStringAsync();
            var rawList = JsonSerializer.Deserialize<List<TrTierPlayer>>(json, JsonOpts) ?? new List<TrTierPlayer>();

            _cache.Set(CacheKey, rawList, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheTtl
            });

            return rawList;
        }
        catch
        {
            return new List<TrTierPlayer>();
        }
    }

    public async Task<List<FormattedLeaderboardItem>> GetLeaderboardAsync(string? mode = null)
    {
        var rawList = await FetchRankingCachedAsync();
        if (rawList.Count == 0) return new List<FormattedLeaderboardItem>();

        string selectedMode = mode?.Trim().ToLowerInvariant() ?? "overall";
        List<TrTierPlayer> sortedList;

        if (selectedMode != "overall")
        {
            sortedList = rawList
                .Where(p => !string.IsNullOrWhiteSpace(p.Name) && p.KitTiers.ContainsKey(selectedMode))
                .OrderBy(p => GetTierWeight(p.KitTiers[selectedMode]))
                .ThenByDescending(p => p.TotalPoints)
                .Take(100)
                .ToList();
        }
        else
        {
            sortedList = rawList
                .Where(p => !string.IsNullOrWhiteSpace(p.Name))
                .OrderBy(p => p.Position)
                .Take(100)
                .ToList();
        }

        return sortedList.Select((p, index) =>
        {
            string displayTier = "LT3";

            if (selectedMode != "overall" && p.KitTiers.TryGetValue(selectedMode, out var specificTier))
            {
                displayTier = specificTier;
            }
            else if (p.KitTiers.TryGetValue("uhc", out var uhcTier))
            {
                displayTier = uhcTier;
            }
            else if (p.KitTiers.Count > 0)
            {
                displayTier = p.KitTiers.Values.First();
            }

            return new FormattedLeaderboardItem
            {
                Rank = index + 1,
                Username = p.Name,
                Clan = "[PVP]",
                Title = p.Title?.Name ?? "Dövüşçü",
                MainTier = displayTier,
                TierColor = GetTierColor(displayTier),
                Points = p.TotalPoints,
                KitTiers = p.KitTiers
            };
        }).ToList();
    }

    public async Task<PlayerProfileDto?> GetPlayerProfileAsync(string username)
    {
        var rawList = await FetchRankingCachedAsync();
        var player = rawList.FirstOrDefault(p => string.Equals(p.Name, username, StringComparison.OrdinalIgnoreCase));
        if (player == null) return null;

        return new PlayerProfileDto
        {
            Username = player.Name,
            Clan = "[PVP]",
            Title = player.Title?.Name ?? "Dövüşçü",
            TotalPoints = player.TotalPoints,
            GlobalRank = player.Position,
            Region = player.Region,
            KitTiers = player.KitTiers,
            PeakTiers = player.PeakTiers
        };
    }

    private static int GetTierWeight(string tier) => tier.ToUpperInvariant() switch
    {
        "HT1" => 1,
        "LT1" => 2,
        "HT2" => 3,
        "LT2" => 4,
        "HT3" => 5,
        "LT3" => 6,
        "HT4" => 7,
        "LT4" => 8,
        "HT5" => 9,
        "LT5" => 10,
        _ => 99
    };

    private static string GetTierColor(string tier) => tier?.ToUpper() switch
    {
        var t when t != null && t.StartsWith("HT1") => "text-amber-300 border-amber-500/40 bg-amber-500/10",
        var t when t != null && t.StartsWith("LT1") => "text-[#ff4e98] border-[#ff4e98]/40 bg-[#ff4e98]/10",
        var t when t != null && t.StartsWith("HT2") => "text-purple-300 border-purple-500/40 bg-purple-500/10",
        var t when t != null && t.StartsWith("LT2") => "text-blue-300 border-blue-500/40 bg-blue-500/10",
        var t when t != null && t.StartsWith("HT3") => "text-emerald-300 border-emerald-500/40 bg-emerald-500/10",
        _ => "text-gray-300 border-gray-600/40 bg-gray-500/10"
    };
}
