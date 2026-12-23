namespace RevoltPvP.Api.Models;

// 2. CANLI DESTEK BİLETİ & SOHBET MESAJLARI (/support ve /panel/support için)
public class Ticket
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Status { get; set; } = "Açık"; // Açık, Yanıtlandı, Üst Birimde, Çözüldü, Kapatıldı
    public string? ClaimedBy { get; set; }
    // Mesaj geçmişini JSON olarak saklar (Sıfır join maliyeti, maksimum hız)
    public string MessagesJson { get; set; } = "[]";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
