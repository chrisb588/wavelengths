using Microsoft.AspNetCore.Identity;

namespace Wavelengths.Core.Identity;

// The signed-in user. Extends IdentityUser so we can attach Spotify-specific
// fields as the auth and profile features are built out.
public class ApplicationUser : IdentityUser
{
    // Display name shown across forums and profiles. Defaults to the Spotify
    // display name on first sign-in.
    public string? DisplayName { get; set; }

    // Spotify's stable user id, captured at sign-in. Used to fetch profile,
    // currently-playing, and top-items data later.
    public string? SpotifyId { get; set; }
}
