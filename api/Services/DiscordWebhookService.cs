using System.Net.Http.Json;

namespace RevoltPvP.Api.Services;

public interface IDiscordWebhookService
{
    Task SendTicketCreatedAsync(int ticketId, string username, string category, string title, string previewText);
    Task SendTicketEscalatedAsync(int ticketId, string username, string category, string title, string escalatedBy);
}

public class DiscordWebhookService : IDiscordWebhookService
{
    private readonly IHttpClientFactory _httpFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<DiscordWebhookService> _logger;

    public DiscordWebhookService(
        IHttpClientFactory httpFactory,
        IConfiguration config,
        ILogger<DiscordWebhookService> logger)
    {
        _httpFactory = httpFactory;
        _config = config;
        _logger = logger;
    }

    public Task SendTicketCreatedAsync(int ticketId, string username, string category, string title, string previewText)
    {
        var shortPreview = previewText.Length > 260 ? previewText[..260] + "..." : previewText;
        var frontendUrl = (_config["Frontend:Url"] ?? "http://localhost:4321").TrimEnd('/');
        var payload = new
        {
            username = "MC PvP Destek Botu",
            embeds = new[]
            {
                new
                {
                    title = $"🎫 Yeni Destek Bileti #{ticketId}",
                    description = $"**Konu:** {title}\n\n{shortPreview}",
                    color = 16731800, // #ff4e98
                    fields = new object[]
                    {
                        new { name = "Oyuncu", value = username, inline = true },
                        new { name = "Kategori", value = category, inline = true },
                        new { name = "Panel", value = $"[Destek Panelini Aç]({frontendUrl}/panel/support)", inline = false }
                    },
                    timestamp = DateTime.UtcNow.ToString("O")
                }
            }
        };

        return PostEmbedAsync(payload);
    }

    public Task SendTicketEscalatedAsync(int ticketId, string username, string category, string title, string escalatedBy)
    {
        var frontendUrl = (_config["Frontend:Url"] ?? "http://localhost:4321").TrimEnd('/');
        var payload = new
        {
            username = "MC PvP Destek Botu",
            embeds = new[]
            {
                new
                {
                    title = $"⚠️ Bilet Üst Birime Devredildi #{ticketId}",
                    description = $"**Konu:** {title}",
                    color = 16098851, // Amber #f59e0b
                    fields = new object[]
                    {
                        new { name = "Oyuncu", value = username, inline = true },
                        new { name = "Kategori", value = category, inline = true },
                        new { name = "Devreden Yetkili", value = escalatedBy, inline = true },
                        new { name = "Panel", value = $"[Destek Panelinde İncele]({frontendUrl}/panel/support)", inline = false }
                    },
                    timestamp = DateTime.UtcNow.ToString("O")
                }
            }
        };

        return PostEmbedAsync(payload);
    }

    private async Task PostEmbedAsync(object payload)
    {
        var webhookUrl = _config["Discord:SupportWebhookUrl"];
        if (string.IsNullOrWhiteSpace(webhookUrl))
            return;

        try
        {
            var client = _httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(4);
            using var res = await client.PostAsJsonAsync(webhookUrl.Trim(), payload);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("Discord webhook HTTP {StatusCode} döndürdü.", (int)res.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Discord webhook bildirimi gönderilemedi.");
        }
    }
}
