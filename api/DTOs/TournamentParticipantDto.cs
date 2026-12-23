// Turnuva Katılımcı DTO
public class TournamentParticipantDto
{
    public string Name { get; set; } = string.Empty;
    public List<string> Members { get; set; } = new();
    public object? Score { get; set; } = "-";
    public bool IsWinner { get; set; } = false;
    public bool IsBye { get; set; } = false;
}
