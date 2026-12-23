namespace RevoltPvP.Api.Models;

// OYUNCU MESAJ KAYITLARI (Oyun İçi Sohbet & Site İçi Mesajlar - MC Köprü Uyumlu)
public class PlayerMessageLog
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Source { get; set; } = "Minecraft"; // Minecraft, SiteDuvar, DestekBileti
    public string Channel { get; set; } = "global"; // duel, uhc, global, wall, ticket
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
