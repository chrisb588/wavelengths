using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Wavelengths.Core.Services;

public sealed record SpotifyCurrentlyPlaying(
    bool IsPlaying,
    string TrackName,
    string ArtistName,
    string? AlbumArtUrl,
    string SpotifyUrl);

public sealed record SpotifyArtist(
    string Name,
    string? ImageUrl,
    string SpotifyUrl);

public sealed record SpotifyTrack(
    string Name,
    string ArtistName,
    string? AlbumArtUrl,
    string SpotifyUrl);

public sealed record SpotifyPublicUser(
    string? DisplayName,
    string? ImageUrl);

public sealed record SpotifySearchTrack(
    string SpotifyTrackId,
    string TrackName,
    string ArtistName,
    string? AlbumArtUrl,
    string? SpotifyUrl);

public interface ISpotifyService
{
    Task<SpotifyCurrentlyPlaying?> GetCurrentlyPlayingAsync(string accessToken);
    Task<IReadOnlyList<SpotifyArtist>> GetTopArtistsAsync(string accessToken, int limit = 5);
    Task<IReadOnlyList<SpotifyTrack>> GetTopTracksAsync(string accessToken, int limit = 5);
    Task<SpotifyPublicUser?> GetPublicUserAsync(string accessToken, string spotifyId);
    Task<IReadOnlyList<SpotifySearchTrack>> SearchTracksAsync(string accessToken, string query, int limit = 5);
}

public sealed class SpotifyService(HttpClient http) : ISpotifyService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public async Task<SpotifyCurrentlyPlaying?> GetCurrentlyPlayingAsync(string accessToken)
    {
        using var req = BuildRequest(HttpMethod.Get, "me/player/currently-playing", accessToken);
        var resp = await http.SendAsync(req);
        if (resp.StatusCode == HttpStatusCode.NoContent) return null;
        resp.EnsureSuccessStatusCode();

        var root = await ReadAsync<CurrentlyPlayingResponse>(resp);
        if (root?.Item is null) return null;

        return new SpotifyCurrentlyPlaying(
            root.IsPlaying,
            root.Item.Name,
            string.Join(", ", root.Item.Artists.Select(a => a.Name)),
            PickImage(root.Item.Album?.Images),
            root.Item.ExternalUrls?.Spotify ?? string.Empty);
    }

    public async Task<IReadOnlyList<SpotifyArtist>> GetTopArtistsAsync(string accessToken, int limit = 5)
    {
        using var req = BuildRequest(HttpMethod.Get, $"me/top/artists?limit={limit}", accessToken);
        var resp = await http.SendAsync(req);
        resp.EnsureSuccessStatusCode();

        var root = await ReadAsync<TopItemsResponse<ArtistItem>>(resp);
        if (root?.Items is null) return [];

        return root.Items.Select(a => new SpotifyArtist(
            a.Name,
            PickImage(a.Images),
            a.ExternalUrls?.Spotify ?? string.Empty)).ToList();
    }

    public async Task<IReadOnlyList<SpotifyTrack>> GetTopTracksAsync(string accessToken, int limit = 5)
    {
        using var req = BuildRequest(HttpMethod.Get, $"me/top/tracks?limit={limit}", accessToken);
        var resp = await http.SendAsync(req);
        resp.EnsureSuccessStatusCode();

        var root = await ReadAsync<TopItemsResponse<TrackItem>>(resp);
        if (root?.Items is null) return [];

        return root.Items.Select(t => new SpotifyTrack(
            t.Name,
            string.Join(", ", t.Artists.Select(a => a.Name)),
            PickImage(t.Album?.Images),
            t.ExternalUrls?.Spotify ?? string.Empty)).ToList();
    }

    public async Task<IReadOnlyList<SpotifySearchTrack>> SearchTracksAsync(string accessToken, string query, int limit = 5)
    {
        var encoded = Uri.EscapeDataString(query);
        using var req = BuildRequest(HttpMethod.Get, $"search?q={encoded}&type=track&limit={limit}", accessToken);
        var resp = await http.SendAsync(req);
        resp.EnsureSuccessStatusCode();

        var root = await ReadAsync<SearchResponse>(resp);
        if (root?.Tracks?.Items is null) return [];

        return root.Tracks.Items.Select(t => new SpotifySearchTrack(
            t.Id,
            t.Name,
            string.Join(", ", t.Artists.Select(a => a.Name)),
            PickImage(t.Album?.Images),
            t.ExternalUrls?.Spotify)).ToList();
    }

    public async Task<SpotifyPublicUser?> GetPublicUserAsync(string accessToken, string spotifyId)
    {
        using var req = BuildRequest(HttpMethod.Get, $"users/{Uri.EscapeDataString(spotifyId)}", accessToken);
        var resp = await http.SendAsync(req);
        if (resp.StatusCode == HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();

        var root = await ReadAsync<PublicUserResponse>(resp);
        if (root is null) return null;

        return new SpotifyPublicUser(root.DisplayName, PickImage(root.Images));
    }

    private static HttpRequestMessage BuildRequest(HttpMethod method, string relativeUrl, string accessToken)
    {
        var req = new HttpRequestMessage(method, relativeUrl);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return req;
    }

    private static async Task<T?> ReadAsync<T>(HttpResponseMessage resp)
    {
        await using var stream = await resp.Content.ReadAsStreamAsync();
        return await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions);
    }

    // Prefer an image close to 300 px; fall back to the first available.
    private static string? PickImage(ImageItem[]? images) =>
        images?.FirstOrDefault(i => i.Width is >= 100 and <= 400)?.Url
        ?? images?.FirstOrDefault()?.Url;

    // ── private deserialization types ──────────────────────────────────────

    private sealed class CurrentlyPlayingResponse
    {
        public bool IsPlaying { get; set; }
        public TrackItem? Item { get; set; }
    }

    private sealed class TopItemsResponse<T>
    {
        public T[]? Items { get; set; }
    }

    private sealed class ArtistItem
    {
        public string Name { get; set; } = string.Empty;
        public ImageItem[]? Images { get; set; }
        public ExternalUrls? ExternalUrls { get; set; }
    }

    private sealed class TrackItem
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public ArtistItem[] Artists { get; set; } = [];
        public AlbumItem? Album { get; set; }
        public ExternalUrls? ExternalUrls { get; set; }
    }

    private sealed class SearchResponse
    {
        public TracksContainer? Tracks { get; set; }
    }

    private sealed class TracksContainer
    {
        public TrackItem[]? Items { get; set; }
    }

    private sealed class AlbumItem
    {
        public ImageItem[]? Images { get; set; }
    }

    private sealed class ImageItem
    {
        public string Url { get; set; } = string.Empty;
        public int? Width { get; set; }
    }

    private sealed class ExternalUrls
    {
        public string Spotify { get; set; } = string.Empty;
    }

    private sealed class PublicUserResponse
    {
        public string? DisplayName { get; set; }
        public ImageItem[]? Images { get; set; }
    }
}
