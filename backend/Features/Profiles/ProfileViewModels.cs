using Wavelengths.Core.Services;

namespace Wavelengths.Features.Profiles;

public sealed class ProfileViewModel
{
    public required string DisplayName { get; init; }
    public bool IsOwnProfile { get; init; }
    public bool SpotifyUnavailable { get; init; }
    public string? AvatarUrl { get; init; }
    public SpotifyCurrentlyPlaying? CurrentlyPlaying { get; init; }
    public IReadOnlyList<SpotifyArtist> TopArtists { get; init; } = [];
    public IReadOnlyList<SpotifyTrack> TopTracks { get; init; } = [];
}
