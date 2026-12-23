namespace RevoltPvP.Api.Models;

// MAĞAZA SİPARİŞ & TESLİMAT KAYDI (Market + Oyun Köprüsü Senkronu)
public class OrderRecord
{
    public int Id { get; set; }
    public string BuyerUsername { get; set; } = string.Empty;
    public string TargetUsername { get; set; } = string.Empty;
    public string ItemId { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int Price { get; set; }
    public bool IsGift { get; set; } = false;
    public string Status { get; set; } = "BEKLİYOR"; // BEKLİYOR, TAMAMLANDI
    public string? PendingCommandIdsJson { get; set; } // Örn: "[12, 13]"
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeliveredAt { get; set; }
}
