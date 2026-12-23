// 12. DENETİM KAYITLARI (AUDIT LOG)
public class AuditLogEntry
{
    public int Id { get; set; }
    public string Actor { get; set; } = "Sistem";
    public string Role { get; set; } = "Admin";
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
