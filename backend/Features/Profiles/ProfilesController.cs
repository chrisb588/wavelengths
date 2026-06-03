using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Services;

namespace Wavelengths.Features.Profiles;

[Authorize]
public class ProfilesController(
    UserManager<ApplicationUser> userManager,
    ISpotifyService spotify) : Controller
{
    // GET /Profiles — UC-12: view own profile
    public async Task<IActionResult> Index()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        var accessToken = await userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token");
        if (string.IsNullOrEmpty(accessToken))
            return View(new ProfileViewModel { DisplayName = DisplayName(user), IsOwnProfile = true, SpotifyUnavailable = true });

        try
        {
            var cpTask      = spotify.GetCurrentlyPlayingAsync(accessToken);
            var artistsTask = spotify.GetTopArtistsAsync(accessToken);
            var tracksTask  = spotify.GetTopTracksAsync(accessToken);
            await Task.WhenAll(cpTask, artistsTask, tracksTask);

            return View(new ProfileViewModel
            {
                DisplayName      = DisplayName(user),
                IsOwnProfile     = true,
                CurrentlyPlaying = cpTask.Result,
                TopArtists       = artistsTask.Result,
                TopTracks        = tracksTask.Result,
            });
        }
        catch (HttpRequestException)
        {
            return View(new ProfileViewModel { DisplayName = DisplayName(user), IsOwnProfile = true, SpotifyUnavailable = true });
        }
    }

    // GET /Profiles/Show/{id} — UC-13: view another user's profile
    // {id} is the target user's UserName (= Spotify ID stored at sign-in).
    public async Task<IActionResult> Show(string id)
    {
        var target = await userManager.FindByNameAsync(id);
        if (target is null) return View("NotFound");

        var current = await userManager.GetUserAsync(User);
        if (current?.UserName == id)
            return RedirectToAction(nameof(Index));

        if (!string.IsNullOrEmpty(target.SpotifyId))
        {
            var token = await userManager.GetAuthenticationTokenAsync(target, "Spotify", "access_token");
            if (!string.IsNullOrEmpty(token))
            {
                try
                {
                    var avatarTask  = spotify.GetPublicUserAsync(token, target.SpotifyId);
                    var cpTask      = spotify.GetCurrentlyPlayingAsync(token);
                    var artistsTask = spotify.GetTopArtistsAsync(token);
                    var tracksTask  = spotify.GetTopTracksAsync(token);
                    await Task.WhenAll(avatarTask, cpTask, artistsTask, tracksTask);

                    return View(new ProfileViewModel
                    {
                        DisplayName      = DisplayName(target),
                        IsOwnProfile     = false,
                        AvatarUrl        = avatarTask.Result?.ImageUrl,
                        CurrentlyPlaying = cpTask.Result,
                        TopArtists       = artistsTask.Result,
                        TopTracks        = tracksTask.Result,
                    });
                }
                catch (HttpRequestException) { }
            }
        }

        return View(new ProfileViewModel
        {
            DisplayName        = DisplayName(target),
            IsOwnProfile       = false,
            SpotifyUnavailable = true,
        });
    }

    private static string DisplayName(ApplicationUser u) =>
        u.DisplayName ?? u.UserName ?? string.Empty;
}
