// 8. OYUNCU PROFİL DUVARI / ZİYARETÇİ DEFTERİ (/profile/[user] için)
public class WallPost
{
    public int Id { get; set; }
    public string TargetUsername { get; set; } = string.Empty;
    public string AuthorUsername { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
