namespace RevoltPvP.Api.Models;

// Ana Sayfa Canlı Yayın Akış Çubuğu (Live Streamer Ticker)
public class LiveStream
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Platform { get; set; } = "Kick"; // Kick, Twitch, YouTube, TikTok
    public string StreamUrl { get; set; } = string.Empty;
    public string Title { get; set; } = "MC PvP Canlı Yayın!";
    public bool IsActive { get; set; } = true;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddHours(3);
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
