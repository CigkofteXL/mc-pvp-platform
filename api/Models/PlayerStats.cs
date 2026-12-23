namespace RevoltPvP.Api.Models;

// OYUN İÇİ GERÇEK İSTATİSTİKLER (Duel + UHC Köprü Senkronu)
public class PlayerStats
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;

    // Genel / Birleşik Metrikler
    public int Elo { get; set; } = 1000;
    public int Kills { get; set; } = 0;
    public int Deaths { get; set; } = 0;
    public int Wins { get; set; } = 0;
    public int Losses { get; set; } = 0;
    public int BestKillstreak { get; set; } = 0;
    public int PlaytimeMinutes { get; set; } = 0;

    // Duel Sunucusu Metrikleri
    public int DuelElo { get; set; } = 1000;
    public int DuelKills { get; set; } = 0;
    public int DuelDeaths { get; set; } = 0;
    public int DuelWins { get; set; } = 0;
    public int DuelLosses { get; set; } = 0;

    // UHC Sunucusu Metrikleri
    public int UhcElo { get; set; } = 1000;
    public int UhcKills { get; set; } = 0;
    public int UhcDeaths { get; set; } = 0;
    public int UhcWins { get; set; } = 0;
    public int UhcLosses { get; set; } = 0;

    // Çevrimiçi Durum
    public bool IsOnline { get; set; } = false;
    public string? CurrentServer { get; set; } // duel, uhc
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
