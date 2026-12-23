namespace RevoltPvP.Api.Models;

// OYUNCU CEZA SİCİLİ (BAN / MUTE / KICK / WARN - Web Panel & MC Köprü Uyumlu)
public class PlayerPunishment
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Type { get; set; } = "MUTE"; // BAN, TEMPBAN, MUTE, TEMPMUTE, KICK, WARN
    public string Reason { get; set; } = string.Empty;
    public string Duration { get; set; } = "Kalıcı";
    public string IssuedBy { get; set; } = "Sistem";
    public string Server { get; set; } = "all"; // duel, uhc, all
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? RevokedBy { get; set; }
}
