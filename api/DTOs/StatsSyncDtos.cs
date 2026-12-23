namespace RevoltPvP.Api.DTOs;

public class StatsSyncMatchDto
{
    public string? MatchCode { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? Server { get; set; } // duel, uhc
    public string Mode { get; set; } = "1v1 Arena";
    public string Opponent { get; set; } = "Rakip";
    public string Result { get; set; } = "GALİBİYET"; // GALİBİYET, MAĞLUBİYET, BERABERE
    public string Score { get; set; } = "-";
    public string? EloChange { get; set; }
    public DateTime? PlayedAt { get; set; }
}

public class StatsSyncPlayerDto
{
    public string Username { get; set; } = string.Empty;
    public string? Mode { get; set; } = "set"; // "set" (anlık toplam) veya "increment" (artış/delta)
    public string? Server { get; set; } // "duel", "uhc", "all"

    public int? Elo { get; set; }
    public int? Kills { get; set; }
    public int? Deaths { get; set; }
    public int? Wins { get; set; }
    public int? Losses { get; set; }
    public int? BestKillstreak { get; set; }
    public int? PlaytimeMinutes { get; set; }

    public int? DuelElo { get; set; }
    public int? DuelKills { get; set; }
    public int? DuelDeaths { get; set; }
    public int? DuelWins { get; set; }
    public int? DuelLosses { get; set; }

    public int? UhcElo { get; set; }
    public int? UhcKills { get; set; }
    public int? UhcDeaths { get; set; }
    public int? UhcWins { get; set; }
    public int? UhcLosses { get; set; }

    public bool? IsOnline { get; set; }
    public string? CurrentServer { get; set; }
}

public class StatsSyncPayloadDto
{
    public string? Server { get; set; } // duel, uhc
    public List<StatsSyncPlayerDto>? Players { get; set; }
    public List<StatsSyncMatchDto>? Matches { get; set; }

    // Tekil oyuncu gönderimi kolaylığı (eklenti tek obje yollarsa da kabul eder)
    public string? Username { get; set; }
    public string? Mode { get; set; }
    public int? Elo { get; set; }
    public int? Kills { get; set; }
    public int? Deaths { get; set; }
    public int? Wins { get; set; }
    public int? Losses { get; set; }
    public int? BestKillstreak { get; set; }
    public int? PlaytimeMinutes { get; set; }
    public bool? IsOnline { get; set; }
}

public class ServerHeartbeatDto
{
    public string Server { get; set; } = "duel"; // duel, uhc
    public bool Online { get; set; } = true;
    public int OnlinePlayers { get; set; } = 0;
    public int MaxPlayers { get; set; } = 100;
    public double Tps { get; set; } = 20.0;
    public string? Version { get; set; }
    public List<string>? OnlineUsernames { get; set; }
}
