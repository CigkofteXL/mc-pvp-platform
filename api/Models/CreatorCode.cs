namespace RevoltPvP.Api.Models;

// Yayıncı / İçerik Üreticisi Ortaklık Kodu (Creator Code)
public class CreatorCode
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty; // Örn: PVP, CREATOR (Büyük harf, benzersiz)
    public string OwnerUsername { get; set; } = string.Empty; // Komisyonun yatacağı yayıncı nicki
    public int CommissionPercent { get; set; } = 10; // Varsayılan %10 kredi komisyon
    public int TotalUses { get; set; } = 0;
    public int TotalEarnedRd { get; set; } = 0;
    public bool IsActive { get; set; } = true;
    public string CreatedBy { get; set; } = "Kurucu";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
