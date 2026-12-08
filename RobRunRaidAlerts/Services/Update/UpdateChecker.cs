using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json.Serialization;

namespace RobRunRaidAlerts.Services.Update;

/// <summary>A newer release on GitHub than the running build.</summary>
public sealed record UpdateInfo(string Tag, string Url);

/// <summary>
/// Checks GitHub Releases (not git) for a newer version. Only notifies — the user
/// downloads the new zip themselves. Releases are made by .github/workflows/release.yml
/// from v* tags; a tag with a suffix (v0.1.0-beta.1) is published as a pre-release.
/// Stable builds are only offered stable releases; beta builds are offered newer betas too.
/// </summary>
public static class UpdateChecker
{
    private const string ReleasesApi =
        "https://api.github.com/repos/NovexPlay/RobRunAlerts/releases?per_page=30";

    /// <summary>
    /// The running version, e.g. "0.1.0" or "0.1.0-beta.1" (from &lt;Version&gt; in the .csproj,
    /// or the release tag in release builds).
    /// </summary>
    public static string Current { get; } =
        (Assembly.GetEntryAssembly()?
             .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
         ?? "0.0.0")
        .Split('+')[0];   // drop the "+<commit>" the SDK appends

    /// <summary>The newer release, or null if up to date, there are no releases yet, or GitHub can't be reached.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            if (SemVer.Parse(Current) is not { } current) return null;

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"RobRunRaidAlerts/{Current}");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            var releases = await http.GetFromJsonAsync<List<Release>>(ReleasesApi, ct) ?? [];

            UpdateInfo? best = null;
            SemVer? bestVersion = null;
            foreach (var r in releases)
            {
                if (r.Draft || r.TagName is null || r.HtmlUrl is null) continue;
                if (r.Prerelease && !current.IsPrerelease) continue;
                if (SemVer.Parse(r.TagName) is not { } v) continue;
                if (v.CompareTo(current) <= 0) continue;
                if (bestVersion is null || v.CompareTo(bestVersion) > 0)
                {
                    bestVersion = v;
                    best        = new UpdateInfo(r.TagName, r.HtmlUrl);
                }
            }
            return best;
        }
        catch (Exception)   // offline, rate-limited (60/h per IP), bad JSON
        {
            return null;
        }
    }

    private sealed class Release
    {
        [JsonPropertyName("tag_name")]   public string? TagName    { get; set; }
        [JsonPropertyName("html_url")]   public string? HtmlUrl    { get; set; }
        [JsonPropertyName("draft")]      public bool    Draft      { get; set; }
        [JsonPropertyName("prerelease")] public bool    Prerelease { get; set; }
    }

    /// <summary>Minimal semantic version: 1.2.3 or 1.2.3-beta.4. A release beats its pre-releases.</summary>
    private sealed record SemVer(int Major, int Minor, int Patch, string[] Pre) : IComparable<SemVer>
    {
        public bool IsPrerelease => Pre.Length > 0;

        public static SemVer? Parse(string s)
        {
            s = s.Trim().TrimStart('v', 'V').Split('+')[0];
            var dash  = s.IndexOf('-');
            var core  = (dash < 0 ? s : s[..dash]).Split('.');
            var pre   = dash < 0 ? Array.Empty<string>() : s[(dash + 1)..].Split('.');
            if (core.Length is < 2 or > 3) return null;
            if (!int.TryParse(core[0], out var a) || !int.TryParse(core[1], out var b)) return null;
            var c = 0;
            if (core.Length == 3 && !int.TryParse(core[2], out c)) return null;
            return new SemVer(a, b, c, pre);
        }

        public int CompareTo(SemVer? o)
        {
            if (o is null) return 1;
            int r = Major.CompareTo(o.Major);
            if (r == 0) r = Minor.CompareTo(o.Minor);
            if (r == 0) r = Patch.CompareTo(o.Patch);
            if (r != 0) return r;
            if (Pre.Length == 0 || o.Pre.Length == 0) return o.Pre.Length.CompareTo(Pre.Length);
            for (int i = 0; i < Math.Min(Pre.Length, o.Pre.Length); i++)
            {
                bool n1 = int.TryParse(Pre[i], out var x), n2 = int.TryParse(o.Pre[i], out var y);
                r = n1 && n2 ? x.CompareTo(y)
                  : n1 ? -1 : n2 ? 1
                  : string.CompareOrdinal(Pre[i], o.Pre[i]);
                if (r != 0) return r;
            }
            return Pre.Length.CompareTo(o.Pre.Length);
        }
    }
}
