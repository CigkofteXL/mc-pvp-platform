namespace RevoltPvP.Api.DTOs;

public class PlayerMatchRecordDto
{
    public string? Id { get; set; }
    public string Server { get; set; } = "duel";
    public string Mode { get; set; } = "1v1 Arena";
    public string Opponent { get; set; } = string.Empty;
    public string Result { get; set; } = "GALİBİYET";
    public string Score { get; set; } = "-";
    public string? EloChange { get; set; }
    public string Time { get; set; } = string.Empty;
}

public class PlayerProfileDto
{
    public string Username { get; set; } = string.Empty;
    public string Clan { get; set; } = "[PVP]";
    public string Title { get; set; } = "Savaşçı";
    public int TotalPoints { get; set; }
    public int GlobalRank { get; set; }
    public string Region { get; set; } = "TR";
    public bool IsOnline { get; set; } = false;
    public string? CurrentServer { get; set; }
    public Dictionary<string, string> KitTiers { get; set; } = new();
    public Dictionary<string, string> PeakTiers { get; set; } = new();
    public Dictionary<string, bool> RetiredKits { get; set; } = new();

    // Oyun İçi Gerçek İstatistikler (Eklentiden senkron gelmezse null kalır -> frontend "Yakında" gösterir)
    public int? Elo { get; set; }
    public int? DuelElo { get; set; }
    public int? UhcElo { get; set; }
    public int? Kills { get; set; }
    public int? Deaths { get; set; }
    public int? Wins { get; set; }
    public int? Losses { get; set; }
    public int? Killstreak { get; set; }
    public double? PlaytimeHours { get; set; }
    public List<PlayerMatchRecordDto> RecentMatches { get; set; } = new();
}
