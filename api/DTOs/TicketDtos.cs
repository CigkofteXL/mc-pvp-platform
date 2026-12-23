namespace RevoltPvP.Api.DTOs;

public class CreateTicketDto
{
    public string Username { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public class UpdateTicketStatusDto
{
    public string Status { get; set; } = string.Empty; // Açık, İnceleniyor, Çözüldü, Kapatıldı
    public string? ClaimedBy { get; set; }
}

// Bilet & Canlı Sohbet DTO'ları
public class TicketMessageItemDto
{
    public string Sender { get; set; } = string.Empty;
    public string Role { get; set; } = "Oyuncu";
    public bool IsStaff { get; set; } = false;
    public bool IsInternal { get; set; } = false;
    public string Text { get; set; } = string.Empty;
    public string Time { get; set; } = string.Empty;
}
