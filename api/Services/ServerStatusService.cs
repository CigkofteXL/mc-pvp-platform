using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using RevoltPvP.Api.DTOs;

namespace RevoltPvP.Api.Services;

public record ServerNodeStatusDto(
    string Name,
    bool Online,
    int OnlinePlayers,
    int MaxPlayers,
    double Tps,
    string Version,
    DateTime? LastHeartbeatAt
);

public record ServerStatusResponseDto(
    bool Online,
    int TotalOnline,
    int TotalMax,
    double AverageTps,
    string Source,
    DateTime CheckedAt,
    ServerNodeStatusDto Duel,
    ServerNodeStatusDto Uhc
);

public interface IServerStatusService
{
    void RecordHeartbeat(ServerHeartbeatDto dto);
    Task<ServerStatusResponseDto> GetStatusAsync();
}

public class ServerStatusService : IServerStatusService
{
    private const string StatusCacheKey = "mcpvp_server_status_v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan HeartbeatStaleWindow = TimeSpan.FromSeconds(90);

    private static readonly ConcurrentDictionary<string, ServerNodeStatusDto> Heartbeats = new(StringComparer.OrdinalIgnoreCase);

    private readonly IMemoryCache _cache;
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;

    public ServerStatusService(IMemoryCache cache, IHttpClientFactory httpFactory, IConfiguration config)
    {
        _cache = cache;
        _httpFactory = httpFactory;
        _config = config;
    }

    public void RecordHeartbeat(ServerHeartbeatDto dto)
    {
        var key = (dto.Server ?? "duel").Trim().ToLowerInvariant();
        if (key != "duel" && key != "uhc") key = "duel";

        var clampedTps = Math.Round(Math.Clamp(dto.Tps, 0.0, 20.0), 1);
        var label = key == "uhc" ? "Hardcore UHC" : "1v1 Duel";

        Heartbeats[key] = new ServerNodeStatusDto(
            Name: label,
            Online: dto.Online,
            OnlinePlayers: Math.Max(0, dto.OnlinePlayers),
            MaxPlayers: Math.Max(1, dto.MaxPlayers),
            Tps: clampedTps,
            Version: string.IsNullOrWhiteSpace(dto.Version) ? "1.21.2 - 26.x" : dto.Version.Trim(),
            LastHeartbeatAt: DateTime.UtcNow
        );

        // Yeni heartbeat geldiğinde önbelleği tazele
        _cache.Remove(StatusCacheKey);
    }

    public async Task<ServerStatusResponseDto> GetStatusAsync()
    {
        if (_cache.TryGetValue(StatusCacheKey, out ServerStatusResponseDto? cached) && cached != null)
            return cached;

        var now = DateTime.UtcNow;
        var duel = GetFreshNode("duel", "1v1 Duel", now);
        var uhc = GetFreshNode("uhc", "Hardcore UHC", now);

        ServerStatusResponseDto result;

        if (duel.LastHeartbeatAt.HasValue || uhc.LastHeartbeatAt.HasValue)
        {
            var onlineNodes = new[] { duel, uhc }.Where(n => n.Online).ToList();
            var avgTps = onlineNodes.Count > 0 ? Math.Round(onlineNodes.Average(n => n.Tps), 1) : 20.0;
            result = new ServerStatusResponseDto(
                Online: onlineNodes.Count > 0,
                TotalOnline: (duel.Online ? duel.OnlinePlayers : 0) + (uhc.Online ? uhc.OnlinePlayers : 0),
                TotalMax: duel.MaxPlayers + uhc.MaxPlayers,
                AverageTps: avgTps,
                Source: "bridge",
                CheckedAt: now,
                Duel: duel,
                Uhc: uhc
            );
        }
        else
        {
            // Eklentiden henüz heartbeat gelmediyse 30 saniye önbellekli dış ping fallback'i
            var fallback = await QueryFallbackStatusAsync(now);
            result = fallback;
        }

        _cache.Set(StatusCacheKey, result, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheTtl
        });

        return result;
    }

    private static ServerNodeStatusDto GetFreshNode(string key, string displayName, DateTime now)
    {
        if (Heartbeats.TryGetValue(key, out var node) &&
            node.LastHeartbeatAt.HasValue &&
            (now - node.LastHeartbeatAt.Value) <= HeartbeatStaleWindow)
        {
            return node;
        }

        return new ServerNodeStatusDto(
            Name: displayName,
            Online: false,
            OnlinePlayers: 0,
            MaxPlayers: 100,
            Tps: 20.0,
            Version: "1.21.2 - 26.x",
            LastHeartbeatAt: null
        );
    }

    private async Task<ServerStatusResponseDto> QueryFallbackStatusAsync(DateTime now)
    {
        var serverAddress = (_config["ServerStatus:Address"] ?? "play.example.com").Trim();
        var defaultDuel = new ServerNodeStatusDto("1v1 Duel", false, 0, 100, 20.0, "1.21.2 - 26.x", null);
        var defaultUhc = new ServerNodeStatusDto("Hardcore UHC", false, 0, 100, 20.0, "1.21.2 - 26.x", null);

        try
        {
            var client = _httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(3);
            var endpoint = $"https://api.mcsrvstat.us/2/{Uri.EscapeDataString(serverAddress)}";
            using var response = await client.GetAsync(endpoint);
            if (!response.IsSuccessStatusCode)
            {
                return new ServerStatusResponseDto(false, 0, 200, 20.0, "offline", now, defaultDuel, defaultUhc);
            }

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var isOnline = root.TryGetProperty("online", out var onP) && onP.ValueKind == JsonValueKind.True;
            var onlinePlayers = 0;
            var maxPlayers = 200;

            if (root.TryGetProperty("players", out var plP) && plP.ValueKind == JsonValueKind.Object)
            {
                if (plP.TryGetProperty("online", out var pOn) && pOn.TryGetInt32(out var valOn)) onlinePlayers = valOn;
                if (plP.TryGetProperty("max", out var pMax) && pMax.TryGetInt32(out var valMax)) maxPlayers = Math.Max(1, valMax);
            }

            var duelNode = defaultDuel with { Online = isOnline, OnlinePlayers = onlinePlayers, MaxPlayers = maxPlayers };
            return new ServerStatusResponseDto(
                Online: isOnline,
                TotalOnline: onlinePlayers,
                TotalMax: maxPlayers,
                AverageTps: 20.0,
                Source: "fallback",
                CheckedAt: now,
                Duel: duelNode,
                Uhc: defaultUhc
            );
        }
        catch
        {
            return new ServerStatusResponseDto(false, 0, 200, 20.0, "offline", now, defaultDuel, defaultUhc);
        }
    }
}
