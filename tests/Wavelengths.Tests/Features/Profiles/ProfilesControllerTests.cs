using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Services;
using Wavelengths.Features.Profiles;

namespace Wavelengths.Tests.Features.Profiles;

public class ProfilesControllerTests
{
    // -----------------------------------------------------------------------
    // Factory helpers
    // -----------------------------------------------------------------------

    private static UserManager<ApplicationUser> BuildUserManager()
    {
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        return Substitute.For<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null);
    }

    private static ProfilesController BuildController(
        UserManager<ApplicationUser> userManager,
        ISpotifyService spotify,
        string? currentUserName = "current-user")
    {
        var controller = new ProfilesController(userManager, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        if (currentUserName is not null)
        {
            var claims = new[] { new Claim(ClaimTypes.NameIdentifier, currentUserName) };
            var identity = new ClaimsIdentity(claims, "Test");
            controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(identity);
        }

        return controller;
    }

    private static ApplicationUser MakeUser(
        string userName = "current-user",
        string? displayName = "Current User",
        string? spotifyId = "sp-123")
    {
        return new ApplicationUser
        {
            UserName = userName,
            DisplayName = displayName,
            SpotifyId = spotifyId,
        };
    }

    private static SpotifyCurrentlyPlaying MakeCurrentlyPlaying() =>
        new(true, "One More Time", "Daft Punk", "http://art.example.com/img.jpg", "https://open.spotify.com/track/1");

    private static IReadOnlyList<SpotifyArtist> MakeTopArtists() =>
        [new SpotifyArtist("Daft Punk", "http://art.example.com/artist.jpg", "https://open.spotify.com/artist/1")];

    private static IReadOnlyList<SpotifyTrack> MakeTopTracks() =>
        [new SpotifyTrack("One More Time", "Daft Punk", "http://art.example.com/album.jpg", "https://open.spotify.com/track/1")];

    // =======================================================================
    // UC-12 — View Own Profile: Expected behavior
    // =======================================================================

    [Fact]
    public async Task Index_WhenSpotifyDataAvailable_ReturnsViewWithFullProfile()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns("valid-token");

        var currentlyPlaying = MakeCurrentlyPlaying();
        var topArtists = MakeTopArtists();
        var topTracks = MakeTopTracks();

        spotify.GetCurrentlyPlayingAsync("valid-token").Returns(currentlyPlaying);
        spotify.GetTopArtistsAsync("valid-token").Returns(topArtists);
        spotify.GetTopTracksAsync("valid-token").Returns(topTracks);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.True(model.IsOwnProfile);
        Assert.False(model.SpotifyUnavailable);
        Assert.Equal("Current User", model.DisplayName);
        Assert.NotNull(model.CurrentlyPlaying);
        Assert.Equal("One More Time", model.CurrentlyPlaying.TrackName);
        Assert.NotEmpty(model.TopArtists);
        Assert.NotEmpty(model.TopTracks);
    }

    [Fact]
    public async Task Index_WhenCalled_FetchesCurrentlyPlayingTopArtistsAndTopTracks()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetCurrentlyPlayingAsync("valid-token").Returns(MakeCurrentlyPlaying());
        spotify.GetTopArtistsAsync("valid-token").Returns(MakeTopArtists());
        spotify.GetTopTracksAsync("valid-token").Returns(MakeTopTracks());

        var controller = BuildController(userManager, spotify);

        // Act
        await controller.Index();

        // Assert — all three Spotify calls were made
        await spotify.Received(1).GetCurrentlyPlayingAsync("valid-token");
        await spotify.Received(1).GetTopArtistsAsync("valid-token");
        await spotify.Received(1).GetTopTracksAsync("valid-token");
    }

    [Fact]
    public async Task Index_UsesDisplayNameFromUser()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser(displayName: "Wave Rider");

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetCurrentlyPlayingAsync(Arg.Any<string>()).Returns((SpotifyCurrentlyPlaying?)null);
        spotify.GetTopArtistsAsync(Arg.Any<string>()).Returns((IReadOnlyList<SpotifyArtist>)[]);
        spotify.GetTopTracksAsync(Arg.Any<string>()).Returns((IReadOnlyList<SpotifyTrack>)[]);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Equal("Wave Rider", model.DisplayName);
    }

    // =======================================================================
    // UC-12 — View Own Profile: Exceptions
    // =======================================================================

    [Fact]
    public async Task Index_WhenNotListeningToAnything_ReturnsViewWithNullCurrentlyPlaying()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetCurrentlyPlayingAsync("valid-token").Returns((SpotifyCurrentlyPlaying?)null);
        spotify.GetTopArtistsAsync("valid-token").Returns(MakeTopArtists());
        spotify.GetTopTracksAsync("valid-token").Returns(MakeTopTracks());

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Null(model.CurrentlyPlaying);
        Assert.False(model.SpotifyUnavailable);
    }

    [Fact]
    public async Task Index_WhenSpotifyThrowsHttpRequestException_ReturnsViewWithSpotifyUnavailable()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetCurrentlyPlayingAsync("valid-token")
            .ThrowsAsync(new HttpRequestException("Spotify unreachable"));

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.True(model.SpotifyUnavailable);
        Assert.True(model.IsOwnProfile);
    }

    // =======================================================================
    // UC-12 — View Own Profile: Errors (dependency failures)
    // =======================================================================

    [Fact]
    public async Task Index_WhenAccessTokenIsNull_ReturnsViewWithSpotifyUnavailable()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns((string?)null);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.True(model.SpotifyUnavailable);
        Assert.True(model.IsOwnProfile);
        await spotify.DidNotReceive().GetCurrentlyPlayingAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task Index_WhenTopArtistsThrowsHttpRequestException_ReturnsViewWithSpotifyUnavailable()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetCurrentlyPlayingAsync("valid-token").Returns(MakeCurrentlyPlaying());
        spotify.GetTopArtistsAsync("valid-token")
            .ThrowsAsync(new HttpRequestException("Spotify unreachable"));
        spotify.GetTopTracksAsync("valid-token").Returns(MakeTopTracks());

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.True(model.SpotifyUnavailable);
    }

    // =======================================================================
    // UC-12 — View Own Profile: Alternative behavior
    // =======================================================================

    [Fact]
    public async Task Index_WhenAccessTokenIsEmptyString_ReturnsViewWithSpotifyUnavailable()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns(string.Empty);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.True(model.SpotifyUnavailable);
        await spotify.DidNotReceive().GetCurrentlyPlayingAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task Index_WhenUserHasNoDisplayName_FallsBackToUserName()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var user = MakeUser(userName: "sp-123", displayName: null);

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        userManager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
            .Returns((string?)null);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Equal("sp-123", model.DisplayName);
    }

    [Fact]
    public async Task Index_WhenGetUserAsyncReturnsNull_ReturnsChallengeResult()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();

        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns((ApplicationUser?)null);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Index();

        // Assert
        Assert.IsType<ChallengeResult>(result);
    }

    // =======================================================================
    // UC-13 — View Another User's Profile: Expected behavior
    // =======================================================================

    [Fact]
    public async Task Show_WhenTargetUserExists_ReturnsViewWithSpotifyProfile()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user", displayName: "Current User");
        var targetUser = MakeUser(userName: "other-user", displayName: "Other User", spotifyId: "sp-456");

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);
        userManager.GetAuthenticationTokenAsync(targetUser, "Spotify", "access_token")
            .Returns("target-token");

        spotify.GetPublicUserAsync("target-token", "sp-456")
            .Returns(new SpotifyPublicUser("Other User", "http://avatar.example.com/img.jpg"));
        spotify.GetCurrentlyPlayingAsync("target-token").Returns((SpotifyCurrentlyPlaying?)null);
        spotify.GetTopArtistsAsync("target-token").Returns(new List<SpotifyArtist>());
        spotify.GetTopTracksAsync("target-token").Returns(new List<SpotifyTrack>());

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.False(model.IsOwnProfile);
        Assert.Equal("Other User", model.DisplayName);
        Assert.Equal("http://avatar.example.com/img.jpg", model.AvatarUrl);
    }

    [Fact]
    public async Task Show_WhenTargetUserHasPublicAvatar_SetsAvatarUrlOnViewModel()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");
        var targetUser = MakeUser(userName: "other-user", spotifyId: "sp-456");

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);
        userManager.GetAuthenticationTokenAsync(targetUser, "Spotify", "access_token")
            .Returns("target-token");

        spotify.GetPublicUserAsync("target-token", "sp-456")
            .Returns(new SpotifyPublicUser("Other User", "http://avatar.example.com/photo.jpg"));
        spotify.GetCurrentlyPlayingAsync("target-token").Returns((SpotifyCurrentlyPlaying?)null);
        spotify.GetTopArtistsAsync("target-token").Returns(new List<SpotifyArtist>());
        spotify.GetTopTracksAsync("target-token").Returns(new List<SpotifyTrack>());

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Equal("http://avatar.example.com/photo.jpg", model.AvatarUrl);
    }

    // =======================================================================
    // UC-13 — View Another User's Profile: Exceptions
    // =======================================================================

    [Fact]
    public async Task Show_WhenTargetUserNotFound_ReturnsNotFoundView()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();

        userManager.FindByNameAsync("nonexistent-user").Returns((ApplicationUser?)null);

        var controller = BuildController(userManager, spotify);

        // Act
        var result = await controller.Show("nonexistent-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("NotFound", view.ViewName);
    }

    [Fact]
    public async Task Show_WhenTargetHasNoSpotifyId_ReturnsViewWithNullAvatarUrl()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");
        var targetUser = MakeUser(userName: "other-user", spotifyId: null);

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Null(model.AvatarUrl);
        await spotify.DidNotReceive().GetPublicUserAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task Show_WhenTargetHasNoAccessToken_ReturnsViewWithNullAvatarUrl()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");
        var targetUser = MakeUser(userName: "other-user", spotifyId: "sp-456");

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);
        userManager.GetAuthenticationTokenAsync(currentUser, "Spotify", "access_token")
            .Returns((string?)null);

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Null(model.AvatarUrl);
        await spotify.DidNotReceive().GetPublicUserAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    // =======================================================================
    // UC-13 — View Another User's Profile: Errors (dependency failures)
    // =======================================================================

    [Fact]
    public async Task Show_WhenGetPublicUserThrowsHttpRequestException_ReturnsViewWithNullAvatarUrl()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");
        var targetUser = MakeUser(userName: "other-user", spotifyId: "sp-456");

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);
        userManager.GetAuthenticationTokenAsync(currentUser, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetPublicUserAsync("valid-token", "sp-456")
            .ThrowsAsync(new HttpRequestException("Spotify unreachable"));

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert — controller eats the exception; no crash, no avatar
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Null(model.AvatarUrl);
        Assert.False(model.IsOwnProfile);
    }

    [Fact]
    public async Task Show_WhenGetPublicUserReturnsNullImageUrl_SetsNullAvatarUrl()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");
        var targetUser = MakeUser(userName: "other-user", spotifyId: "sp-456");

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);
        userManager.GetAuthenticationTokenAsync(currentUser, "Spotify", "access_token")
            .Returns("valid-token");

        spotify.GetPublicUserAsync("valid-token", "sp-456")
            .Returns(new SpotifyPublicUser("Other User", null));

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Null(model.AvatarUrl);
    }

    // =======================================================================
    // UC-13 — View Another User's Profile: Alternative behavior
    // =======================================================================

    [Fact]
    public async Task Show_WhenViewingOwnUserName_RedirectsToIndex()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");

        userManager.FindByNameAsync("current-user").Returns(currentUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("current-user");

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ProfilesController.Index), redirect.ActionName);
    }

    [Fact]
    public async Task Show_WhenTargetUserDisplayNameIsNull_FallsBackToUserName()
    {
        // Arrange
        var userManager = BuildUserManager();
        var spotify = Substitute.For<ISpotifyService>();
        var currentUser = MakeUser(userName: "current-user");
        var targetUser = MakeUser(userName: "other-user", displayName: null, spotifyId: null);

        userManager.FindByNameAsync("other-user").Returns(targetUser);
        userManager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(currentUser);

        var controller = BuildController(userManager, spotify, currentUserName: "current-user");

        // Act
        var result = await controller.Show("other-user");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ProfileViewModel>(view.Model);
        Assert.Equal("other-user", model.DisplayName);
    }
}
