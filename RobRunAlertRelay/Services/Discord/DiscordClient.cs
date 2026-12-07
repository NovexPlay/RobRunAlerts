using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace RobRunAlertRelay.Services.Discord;

public sealed class DiscordClient : IDisposable
{
    private readonly HttpClient _http;

    public DiscordClient(string botToken)
    {
        _http = new HttpClient();
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bot", botToken);
    }

    public async Task SendMessageAsync(string channelId, string content, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync(
            $"https://discord.com/api/v10/channels/{channelId}/messages",
            new { content },
            ct);
        resp.EnsureSuccessStatusCode();
    }

    public void Dispose() => _http.Dispose();
}
