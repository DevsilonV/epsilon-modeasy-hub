using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ModEasyHub.Core.Repos;

/// <summary>
/// GitHub's REST API without a token (~60 requests per hour and IP). The headers are set on each
/// request, so any <see cref="HttpClient"/> can be passed in.
/// </summary>
public sealed class GitHubReleaseSource(HttpClient http) : IReleaseSource
{
    private const string UserAgent = "EpsilonModEasyHub";
    private const int BufferSize = 81920;

    public async Task<ReleaseFetchResult> GetLatestAsync(RepoRef repo, string? etag, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"https://api.github.com/repos/{repo.Owner}/{repo.Name}/releases/latest");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        request.Headers.UserAgent.ParseAdd(UserAgent);
        if (etag is not null && EntityTagHeaderValue.TryParse(etag, out var tag))
            request.Headers.IfNoneMatch.Add(tag);

        try
        {
            using var response = await http.SendAsync(request, ct);
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK:
                    var body = await response.Content.ReadAsStringAsync(ct);
                    var release = TryParseRelease(body);
                    return release is null
                        ? new ReleaseFetchResult(FetchStatus.NetworkError)
                        : new ReleaseFetchResult(FetchStatus.Fetched, release, response.Headers.ETag?.ToString());
                case HttpStatusCode.NotModified:
                    return new ReleaseFetchResult(FetchStatus.NotModified, ETag: etag);
                case HttpStatusCode.NotFound:
                    return new ReleaseFetchResult(FetchStatus.NoRelease);
                case HttpStatusCode.TooManyRequests:
                    return new ReleaseFetchResult(FetchStatus.RateLimited);
                case HttpStatusCode.Forbidden when IsRateLimitUsedUp(response):
                    return new ReleaseFetchResult(FetchStatus.RateLimited);
                default:
                    return new ReleaseFetchResult(FetchStatus.NetworkError);
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Timeout del HttpClient: nadie canceló, así que es un fallo de red.
            return new ReleaseFetchResult(FetchStatus.NetworkError);
        }
        catch (HttpRequestException)
        {
            return new ReleaseFetchResult(FetchStatus.NetworkError);
        }
    }

    public async Task DownloadAsync(ReleaseAsset asset, Stream destination, IProgress<long>? bytesDownloaded, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, asset.DownloadUrl);
        request.Headers.UserAgent.ParseAdd(UserAgent);

        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var source = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[BufferSize];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
            total += read;
            bytesDownloaded?.Report(total);
        }
    }

    private static bool IsRateLimitUsedUp(HttpResponseMessage response) =>
        response.Headers.TryGetValues("x-ratelimit-remaining", out var values)
        && values.FirstOrDefault()?.Trim() == "0";

    /// <summary>Reads the fields the app needs. Anything missing or of the wrong type → <c>null</c>.</summary>
    private static ReleaseInfo? TryParseRelease(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number
                || !TryGetString(root, "tag_name", out var tagName)
                || !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
                return null;

            var list = new List<ReleaseAsset>();
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object
                    || !TryGetString(asset, "name", out var name)
                    || !asset.TryGetProperty("size", out var size) || size.ValueKind != JsonValueKind.Number
                    || !TryGetString(asset, "browser_download_url", out var url))
                    return null;

                string? digest = asset.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String
                    ? d.GetString()
                    : null;
                list.Add(new ReleaseAsset(name, size.GetInt64(), url, digest));
            }

            return new ReleaseInfo(id.GetInt64(), tagName, list);
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static bool TryGetString(JsonElement element, string property, out string value)
    {
        value = string.Empty;
        if (!element.TryGetProperty(property, out var p) || p.ValueKind != JsonValueKind.String)
            return false;
        value = p.GetString() ?? string.Empty;
        return value.Length > 0;
    }
}
