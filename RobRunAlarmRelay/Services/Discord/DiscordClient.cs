using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RobRunAlarmRelay.Models;

namespace RobRunAlarmRelay.Services.Discord;

public sealed record GuildInfo(string Id, string Name)
{
    public override string ToString() => Name;
}
public sealed record ChannelInfo(string Id, string Name)
{
    public override string ToString() => $"# {Name}";
}

public sealed class DiscordClient : IDisposable
{
    private readonly HttpClient  _http;
    private readonly AppSettings? _settings;
    private readonly string?      _tokenOverride;

    public DiscordClient(AppSettings settings)
    {
        _settings = settings;
        _http     = new HttpClient();
    }

    // For temporary clients (e.g. Settings window browsing before save)
    public DiscordClient(string token)
    {
        _tokenOverride = token;
        _http          = new HttpClient();
    }

    private void SetAuth() =>
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bot",
                _tokenOverride ?? _settings!.BotToken);

    public async Task SendMessageAsync(string channelId, string content, CancellationToken ct = default)
    {
        SetAuth();
        var resp = await _http.PostAsJsonAsync(
            $"https://discord.com/api/v10/channels/{channelId}/messages",
            new { content }, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task<List<GuildInfo>> GetGuildsAsync(CancellationToken ct = default)
    {
        SetAuth();
        var guilds = await _http.GetFromJsonAsync<JsonElement[]>(
            "https://discord.com/api/v10/users/@me/guilds", ct);
        return guilds?
            .Select(g => new GuildInfo(
                g.GetProperty("id").GetString()!,
                g.GetProperty("name").GetString()!))
            .OrderBy(g => g.Name)
            .ToList() ?? [];
    }

    public async Task<List<ChannelInfo>> GetTextChannelsAsync(string guildId, CancellationToken ct = default)
    {
        SetAuth();
        var channels = await _http.GetFromJsonAsync<JsonElement[]>(
            $"https://discord.com/api/v10/guilds/{guildId}/channels", ct);
        return channels?
            .Where(c => c.GetProperty("type").GetInt32() == 0) // 0 = text channel
            .Select(c => new ChannelInfo(
                c.GetProperty("id").GetString()!,
                c.GetProperty("name").GetString()!))
            .OrderBy(c => c.Name)
            .ToList() ?? [];
    }

    public void Dispose() => _http.Dispose();
}
