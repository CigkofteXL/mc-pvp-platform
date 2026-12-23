// 6. SUNUCU EMİR KUYRUĞU (PendingCommands - Web Panelleri ve Market İçin)
public class PendingCommand
{
    public int Id { get; set; }
    public string Command { get; set; } = string.Empty;
    public string Server { get; set; } = "duel"; // duel, uhc
    public string IssuedBy { get; set; } = "Sistem";
    public string Status { get; set; } = "BEKLİYOR"; // BEKLİYOR, TAMAMLANDI
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExecutedAt { get; set; }
}
