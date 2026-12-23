// 3. HABERLER & DUYURULAR (/news ve Ana Sayfa için)
public class NewsArticle
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Category { get; set; } = "Güncelleme"; // Turnuva, Güncelleme, Oynanış, Topluluk
    public string Author { get; set; } = "Yönetim";
    public string AuthorRole { get; set; } = "Kurucu";
    public string Source { get; set; } = "Yönetim Paneli"; // Yönetim Paneli, Discord, Sistem
    public string Date { get; set; } = string.Empty;
    public bool IsPinned { get; set; } = false;
    public string? PrizePool { get; set; }
    public string? ActionUrl { get; set; } = "/tournaments";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
