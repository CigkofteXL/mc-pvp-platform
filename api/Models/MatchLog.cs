// 4. UHC MAÇ LOGLARI ARŞİVİ (/news#mac-loglari için)
public class MatchLog
{
    public int DbId { get; set; }
    public string MatchCode { get; set; } = "UHC-1428"; // Frontend 'id' olarak bekler
    public string Mode { get; set; } = "Solo UHC";
    public string ScenariosJson { get; set; } = "[\"CutClean\",\"Timebomb\"]";
    public string Date { get; set; } = string.Empty;
    public string Duration { get; set; } = "35 dk";
    public int TotalPlayers { get; set; } = 80;
    public string Winner { get; set; } = string.Empty;
    public string? WinnerAvatar { get; set; }
    public int WinnerKills { get; set; }
    public string TopKiller { get; set; } = string.Empty;
    public string LogsJson { get; set; } = "[]";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
