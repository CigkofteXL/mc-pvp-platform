using System.Reflection;
using Discord;
using Discord.Interactions;
using Discord.WebSocket;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RevoltDiscordBot.Options;

namespace RevoltDiscordBot.Services;

public sealed class DiscordBotHostedService : IHostedService
{
    private readonly DiscordSocketClient _client;
    private readonly InteractionService _interactions;
    private readonly IServiceProvider _services;
    private readonly DiscordOptions _options;
    private readonly ILogger<DiscordBotHostedService> _logger;

    private bool _commandsRegistered;

    public DiscordBotHostedService(
        DiscordSocketClient client,
        InteractionService interactions,
        IServiceProvider services,
        IOptions<DiscordOptions> options,
        ILogger<DiscordBotHostedService> logger)
    {
        _client = client;
        _interactions = interactions;
        _services = services;
        _options = options.Value;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.BotToken))
        {
            throw new InvalidOperationException(
                "Discord:BotToken tanimlanmamis. Ortam degiskeni (Discord__BotToken) veya appsettings.Development.json uzerinden ayarlayin.");
        }

        _client.Log += OnLogAsync;
        _interactions.Log += OnLogAsync;
        _client.Ready += OnReadyAsync;
        _client.InteractionCreated += OnInteractionCreatedAsync;
        _interactions.SlashCommandExecuted += OnSlashCommandExecutedAsync;

        await _interactions.AddModulesAsync(Assembly.GetExecutingAssembly(), _services);

        await _client.LoginAsync(TokenType.Bot, _options.BotToken);
        await _client.StartAsync();

        _logger.LogInformation("MC PvP Discord Bot baslatildi.");
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _client.Log -= OnLogAsync;
        _interactions.Log -= OnLogAsync;
        _client.Ready -= OnReadyAsync;
        _client.InteractionCreated -= OnInteractionCreatedAsync;
        _interactions.SlashCommandExecuted -= OnSlashCommandExecutedAsync;

        await _client.StopAsync();
        await _client.LogoutAsync();
        _logger.LogInformation("MC PvP Discord Bot durduruldu.");
    }

    private async Task OnReadyAsync()
    {
        if (_commandsRegistered) return;

        try
        {
            if (_options.GuildId != 0)
            {
                await _interactions.RegisterCommandsToGuildAsync(_options.GuildId, deleteMissing: true);
                _logger.LogInformation("Slash komutlari sunucuya kaydedildi (GuildId={GuildId}).", _options.GuildId);
            }
            else
            {
                await _interactions.RegisterCommandsGloballyAsync(deleteMissing: true);
                _logger.LogWarning("Discord:GuildId=0 oldugu icin slash komutlari global kaydedildi (yayilmasi 1 saat surebilir).");
            }

            _commandsRegistered = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Slash komutlari kaydedilirken hata olustu.");
        }
    }

    private async Task OnInteractionCreatedAsync(SocketInteraction interaction)
    {
        try
        {
            var ctx = new SocketInteractionContext(_client, interaction);
            await _interactions.ExecuteCommandAsync(ctx, _services);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Interaction islenirken beklenmeyen hata olustu.");

            if (interaction.Type == InteractionType.ApplicationCommand)
            {
                try
                {
                    if (interaction.HasResponded)
                    {
                        await interaction.FollowupAsync("Komut çalıştırılırken beklenmeyen bir hata oluştu.", ephemeral: true);
                    }
                    else
                    {
                        await interaction.RespondAsync("Komut çalıştırılırken beklenmeyen bir hata oluştu.", ephemeral: true);
                    }
                }
                catch
                {
                    // Etkilesim suresi dolmussa yoksay
                }
            }
        }
    }

    private async Task OnSlashCommandExecutedAsync(SlashCommandInfo command, IInteractionContext context, IResult result)
    {
        if (result.IsSuccess) return;

        _logger.LogWarning("Slash komutu basarisiz (/{Command}): {Error} - {Reason}", command.Name, result.Error, result.ErrorReason);

        var message = result.Error switch
        {
            InteractionCommandError.UnmetPrecondition => $"Yetki hatası: {result.ErrorReason}",
            InteractionCommandError.BadArgs => "Geçersiz komut parametreleri girdiniz.",
            _ => "Komut işlenirken bir hata oluştu."
        };

        try
        {
            if (context.Interaction.HasResponded)
                await context.Interaction.FollowupAsync(message, ephemeral: true);
            else
                await context.Interaction.RespondAsync(message, ephemeral: true);
        }
        catch
        {
            // Etkilesim suresi dolmussa yoksay
        }
    }

    private Task OnLogAsync(LogMessage msg)
    {
        var level = msg.Severity switch
        {
            LogSeverity.Critical => LogLevel.Critical,
            LogSeverity.Error => LogLevel.Error,
            LogSeverity.Warning => LogLevel.Warning,
            LogSeverity.Info => LogLevel.Information,
            LogSeverity.Verbose => LogLevel.Debug,
            LogSeverity.Debug => LogLevel.Trace,
            _ => LogLevel.Information
        };

        _logger.Log(level, msg.Exception, "[Discord:{Source}] {Message}", msg.Source, msg.Message);
        return Task.CompletedTask;
    }
}
