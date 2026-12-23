// 5. ÇOKLU TURNUVA & BRAKET SİSTEMİ (/tournaments için)
public class TournamentEntity
{
    public int DbId { get; set; }
    public string SlugId { get; set; } = string.Empty; // Frontend 'id' olarak bekler (Örn: uhc-3v3-cup)
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PrizePool { get; set; } = "1.750 ₺";
    public string Sponsor { get; set; } = "Topluluk Sponsoru";
    public string ModeLabel { get; set; } = "3v3 Trio";
    public int TeamSize { get; set; } = 3; // 1, 2, 3, 4
    public int BracketSize { get; set; } = 32; // 4, 8, 16, 32
    public string Status { get; set; } = "Kayıtlar Açık";
    public string Date { get; set; } = string.Empty;
    public string ParticipantsJson { get; set; } = "[]"; // Kayıtlı takımlar/oyuncular JSON
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
