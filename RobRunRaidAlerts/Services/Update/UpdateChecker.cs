using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Serialization;

namespace RobRunRaidAlerts.Services.Update;

/// <summary>A newer release on GitHub than the running build.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string Url);

/// <summary>
/// Checks GitHub Releases (not git) for a newer version. Only notifies — the user
/// downloads the new zip themselves. Releases are made by .github/workflows/release.yml
/// from v* tags; /releases/latest ignores drafts and pre-releases.
/// </summary>
public static class UpdateChecker
{
    private const string LatestReleaseApi =
        "https://api.github.com/repos/NovexPlay/RobRunRaidAlerts/releases/latest";

    /// <summary>The running version, e.g. 0.1.0 (from &lt;Version&gt; in the .csproj or the release tag).</summary>
    public static Version Current { get; } =
        Assembly.GetEntryAssembly()?.GetName().Version is { } v
            ? new Version(v.Major, v.Minor, Math.Max(v.Build, 0))
            : new Version(0, 0, 0);

    /// <summary>The newer release, or null if up to date, there are no releases yet, or GitHub can't be reached.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"RobRunRaidAlerts/{Current}");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            var release = await http.GetFromJsonAsync<Release>(LatestReleaseApi, ct);
            if (release?.TagName is not { } tag || release.HtmlUrl is not { } url) return null;
            if (!Version.TryParse(tag.TrimStart('v', 'V').Split('-')[0], out var latest)) return null;

            latest = new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0));
            return latest > Current ? new UpdateInfo(latest, tag, url) : null;
        }
        catch (Exception)   // offline, rate-limited (60/h per IP), no releases yet (404), bad JSON
        {
            return null;
        }
    }

    private sealed class Release
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
    }
}
