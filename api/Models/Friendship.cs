// 9. ARKADAŞLIK & DAVET SİSTEMİ (/profile/me ve /profile/[user] için)
public class Friendship
{
    public int Id { get; set; }
    public string Requester { get; set; } = string.Empty;
    public string Addressee { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Pending, Accepted
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
