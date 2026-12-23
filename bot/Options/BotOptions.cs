namespace RevoltDiscordBot.Options;

public sealed class DiscordOptions
{
    public const string SectionName = "Discord";

    public string BotToken { get; set; } = string.Empty;
    public ulong GuildId { get; set; }
    public List<ulong> StaffRoleIds { get; set; } = [];
    public List<ulong> MediaRoleIds { get; set; } = [];
}

public sealed class ApiOptions
{
    public const string SectionName = "Api";

    public string BaseUrl { get; set; } = "http://localhost:5000";
    public int TimeoutSeconds { get; set; } = 10;
}

public sealed class BridgeOptions
{
    public const string SectionName = "Bridge";

    public string Secret { get; set; } = string.Empty;
}

public sealed class PresenceOptions
{
    public const string SectionName = "Presence";

    public int RefreshIntervalSeconds { get; set; } = 45;
    public string ServerIp { get; set; } = "play.example.com";
}

public sealed class ChannelOptions
{
    public const string SectionName = "Channels";

    /// <summary>Kendini guncelleyen canli sunucu panosu kanali (0 = kapali).</summary>
    public ulong StatusBoardChannelId { get; set; }

    /// <summary>Otomatik UHC mac sonucu kanali (0 = kapali).</summary>
    public ulong UhcResultsChannelId { get; set; }

    /// <summary>Canli magaza ve hediye akisi kanali (0 = kapali).</summary>
    public ulong ShopFeedChannelId { get; set; }

    /// <summary>/yayindayim canli yayin duyuru kanali (0 = kapali).</summary>
    public ulong StreamsChannelId { get; set; }

    public int FeedPollIntervalSeconds { get; set; } = 60;
    public int StreamCooldownMinutes { get; set; } = 240;
}

public sealed class RoleSyncOptions
{
    public const string SectionName = "RoleSync";

    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Web rol adı -> Discord Rol ID eşlemesi.
    /// Örn: "Kurucu", "Koordinatör", "Yönetici", "Gardiyan", "Medya Yöneticisi",
    /// "Etkinlik Yöneticisi", "Moderatör", "Rehber", "Medya", "Medya+", "VIP", "Oyuncu".
    /// </summary>
    public Dictionary<string, ulong> RoleMap { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static string NormalizeRoleKey(string? role) => (role ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "kurucu" => "Kurucu",
        "koordinatör" or "koordinator" => "Koordinatör",
        "yönetici" or "yonetici" => "Yönetici",
        "gardiyan" => "Gardiyan",
        "medya yöneticisi" or "medya yoneticisi" => "Medya Yöneticisi",
        "etkinlik yöneticisi" or "etkinlik yoneticisi" => "Etkinlik Yöneticisi",
        "moderatör" or "moderator" => "Moderatör",
        "rehber" => "Rehber",
        "medya" => "Medya",
        "medya+" => "Medya+",
        "vip" => "VIP",
        "oyuncu" or "player" or "" => "Oyuncu",
        _ => (role ?? "Oyuncu").Trim()
    };

    public bool TryGetRoleId(string? webRole, out ulong roleId)
    {
        var canonical = NormalizeRoleKey(webRole);
        foreach (var kv in RoleMap)
        {
            if (kv.Value == 0) continue;
            if (string.Equals(NormalizeRoleKey(kv.Key), canonical, StringComparison.OrdinalIgnoreCase))
            {
                roleId = kv.Value;
                return true;
            }
        }

        roleId = 0;
        return false;
    }

    public HashSet<ulong> GetAllManagedRoleIds() =>
        RoleMap.Values.Where(id => id != 0).ToHashSet();
}
