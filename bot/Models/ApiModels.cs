using System.Text.Json.Serialization;

namespace RevoltDiscordBot.Models;

// GET /api/server-status
public sealed class ServerNodeStatus
{
    public string Name { get; set; } = string.Empty;
    public bool Online { get; set; }
    public int OnlinePlayers { get; set; }
    public int MaxPlayers { get; set; }
    public double Tps { get; set; }
    public string Version { get; set; } = string.Empty;
    public DateTime? LastHeartbeatAt { get; set; }
}

public sealed class ServerStatusResponse
{
    public bool Online { get; set; }
    public int TotalOnline { get; set; }
    public int TotalMax { get; set; }
    public double AverageTps { get; set; }
    public string Source { get; set; } = string.Empty;
    public DateTime CheckedAt { get; set; }
    public ServerNodeStatus? Duel { get; set; }
    public ServerNodeStatus? Uhc { get; set; }
}

// GET /api/player/{username}
public sealed class PlayerMatchRecord
{
    public string? Id { get; set; }
    public string Server { get; set; } = "duel";
    public string Mode { get; set; } = string.Empty;
    public string Opponent { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string Score { get; set; } = "-";
    public string? EloChange { get; set; }
    public string Time { get; set; } = string.Empty;
}

public sealed class PlayerProfileResponse
{
    public string Username { get; set; } = string.Empty;
    public string Clan { get; set; } = "[PVP]";
    public string Title { get; set; } = "Savaşçı";
    public int TotalPoints { get; set; }
    public int GlobalRank { get; set; }
    public string Region { get; set; } = "TR";
    public bool IsOnline { get; set; }
    public string? CurrentServer { get; set; }
    public Dictionary<string, string> KitTiers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> PeakTiers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, bool> RetiredKits { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public int? Elo { get; set; }
    public int? DuelElo { get; set; }
    public int? UhcElo { get; set; }
    public int? Kills { get; set; }
    public int? Deaths { get; set; }
    public int? Wins { get; set; }
    public int? Losses { get; set; }
    public int? Killstreak { get; set; }
    public double? PlaytimeHours { get; set; }
    public List<PlayerMatchRecord> RecentMatches { get; set; } = [];
}

// GET /api/user/profile/{username}
public sealed class UserProfileResponse
{
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = "Oyuncu";
    public bool IsMediaPlus { get; set; }
    public string? DiscordId { get; set; }
    public string? DiscordTag { get; set; }
    public string? Bio { get; set; }
    public string? FavoriteKit { get; set; }
    public string? CustomTitle { get; set; }
    public string? Youtube { get; set; }
    public string? Twitch { get; set; }
    public string? Tiktok { get; set; }
    public int GgCount { get; set; }
}

// GET /api/leaderboard/server?mode=overall|duel|uhc&limit=10
public sealed class ServerLeaderboardEntry
{
    public int Rank { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = "Oyuncu";
    public string? FavoriteKit { get; set; }
    public int Elo { get; set; }
    public int Kills { get; set; }
    public int Deaths { get; set; }
    public double Kd { get; set; }
    public int Wins { get; set; }
    public int Losses { get; set; }
    public int WinRate { get; set; }
    public int BestKillstreak { get; set; }
    public double PlaytimeHours { get; set; }
    public bool IsOnline { get; set; }
    public string? CurrentServer { get; set; }
}

// GET /api/leaderboard?mode=overall
public sealed class TrTierLeaderboardEntry
{
    public int Rank { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Clan { get; set; } = "[PVP]";
    public string Title { get; set; } = string.Empty;
    public string MainTier { get; set; } = string.Empty;
    public int Points { get; set; }
    public Dictionary<string, string> KitTiers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

// GET /api/admin/players/{username}/record
public sealed class RecordUserProfile
{
    public string Username { get; set; } = string.Empty;
    public string Role { get; set; } = "Oyuncu";
    public int Balance { get; set; }
    public string? FavoriteKit { get; set; }
    public string? DiscordTag { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RecordSummary
{
    public int TotalPunishments { get; set; }
    public int ActivePunishments { get; set; }
    public int TotalBans { get; set; }
    public int TotalMutes { get; set; }
    public int TotalMessages { get; set; }
}

public sealed class PunishmentRecord
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
    public string IssuedBy { get; set; } = string.Empty;
    public string Server { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string StatusLabel { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedBy { get; set; }
}

public sealed class MessageLogRecord
{
    public string Source { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public sealed class PlayerRecordResponse
{
    public string Username { get; set; } = string.Empty;
    public RecordUserProfile? UserProfile { get; set; }
    public RecordSummary Summary { get; set; } = new();
    public List<PunishmentRecord> Punishments { get; set; } = [];
    public List<MessageLogRecord> Messages { get; set; } = [];
}

// GET /api/internal/discord/linked-users & /api/internal/discord/user/{discordId}
public sealed class LinkedDiscordUser
{
    public string Username { get; set; } = string.Empty;
    public string DiscordId { get; set; } = string.Empty;
    public string? DiscordTag { get; set; }
    public string Role { get; set; } = "Oyuncu";
    public bool IsMediaPlus { get; set; }
}

// V2: GET /api/matches/logs
public sealed class MatchLogEntry
{
    public string Id { get; set; } = string.Empty;
    public string Mode { get; set; } = "Solo UHC";
    public List<string> Scenarios { get; set; } = [];
    public string Date { get; set; } = string.Empty;
    public string Duration { get; set; } = string.Empty;
    public int TotalPlayers { get; set; }
    public string Winner { get; set; } = string.Empty;
    public string WinnerAvatar { get; set; } = string.Empty;
    public int WinnerKills { get; set; }
    public string TopKiller { get; set; } = string.Empty;
}

// V2: GET /api/tournaments
public sealed class TournamentSummary
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PrizePool { get; set; } = string.Empty;
    public string Sponsor { get; set; } = string.Empty;
    public string ModeLabel { get; set; } = string.Empty;
    public int TeamSize { get; set; }
    public int BracketSize { get; set; }
    public int RegisteredCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
}

// V2: GET /api/shop/catalog
public sealed class ShopCreditPackage
{
    public string Id { get; set; } = string.Empty;
    public string Amount { get; set; } = string.Empty;
    public string Price { get; set; } = string.Empty;
    public string? Bonus { get; set; }
    public bool Popular { get; set; }
    public string ShopierUrl { get; set; } = string.Empty;
    public string ItemsatisUrl { get; set; } = string.Empty;
}

public sealed class ShopCatalogItemEntry
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int CreditPrice { get; set; }
    public string BillingCycle { get; set; } = string.Empty;
    public string? Tag { get; set; }
    public bool Popular { get; set; }
    public string Desc { get; set; } = string.Empty;
    public List<string> Features { get; set; } = [];
}

public sealed class ShopCatalogResponse
{
    public List<ShopCreditPackage> CreditPackages { get; set; } = [];
    public List<ShopCatalogItemEntry> Items { get; set; } = [];
}

// V2: GET /api/internal/discord/recent-orders
public sealed class RecentOrderEntry
{
    public int Id { get; set; }
    public string BuyerUsername { get; set; } = string.Empty;
    public string TargetUsername { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int Price { get; set; }
    public bool IsGift { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

// V2: GET /api/internal/discord/user/{discordId}/summary
public sealed class DiscordAccountSummary
{
    public string Username { get; set; } = string.Empty;
    public string DiscordId { get; set; } = string.Empty;
    public string Role { get; set; } = "Oyuncu";
    public bool IsMediaPlus { get; set; }
    public int Balance { get; set; }
    public string? FavoriteKit { get; set; }
    public int GgCount { get; set; }
    public List<RecentOrderEntry> RecentOrders { get; set; } = [];
}
