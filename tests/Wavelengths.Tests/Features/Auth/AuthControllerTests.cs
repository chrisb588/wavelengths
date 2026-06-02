using System.Security.Claims;
using AspNet.Security.OAuth.Spotify;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using NSubstitute;
using Wavelengths.Core.Identity;
using Wavelengths.Features.Auth;

namespace Wavelengths.Tests.Features.Auth;

public class AuthControllerTests
{
    // -----------------------------------------------------------------------
    // Factory helpers — UserManager and SignInManager have many constructor
    // dependencies; substituting only what is needed keeps the tests concise.
    // -----------------------------------------------------------------------

    private static UserManager<ApplicationUser> BuildUserManager()
    {
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        return Substitute.For<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null);
    }

    private static SignInManager<ApplicationUser> BuildSignInManager(
        UserManager<ApplicationUser> userManager)
    {
        var contextAccessor = Substitute.For<IHttpContextAccessor>();
        contextAccessor.HttpContext.Returns(new DefaultHttpContext());
        var claimsFactory = Substitute.For<IUserClaimsPrincipalFactory<ApplicationUser>>();
        return Substitute.For<SignInManager<ApplicationUser>>(
            userManager, contextAccessor, claimsFactory, null, null, null, null);
    }

    private static ExternalLoginInfo BuildExternalLoginInfo(
        string spotifyId = "spotify-user-id",
        string name = "Test User",
        string email = "test@example.com")
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, spotifyId),
            new Claim(ClaimTypes.Name, name),
            new Claim(ClaimTypes.Email, email),
        };
        var identity = new ClaimsIdentity(claims, "Spotify");
        var principal = new ClaimsPrincipal(identity);
        return new ExternalLoginInfo(principal, "Spotify", spotifyId, "Spotify");
    }

    private static AuthController BuildController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        var controller = new AuthController(signInManager, userManager)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };
        // Provide a minimal Url helper so Login() can call Url.Action(...)
        // without throwing a NullReferenceException.
        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper
            .Action(Arg.Any<UrlActionContext>())
            .Returns("/Auth/ExternalLoginCallback");
        controller.Url = urlHelper;
        return controller;
    }

    // =======================================================================
    // UC-01 — Sign In with Spotify: Expected behavior
    // =======================================================================

    [Fact]
    public void Login_WhenCalled_ReturnsChallengeWithSpotifyScheme()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        signInManager
            .ConfigureExternalAuthenticationProperties(
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>())
            .Returns(new AuthenticationProperties());

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = controller.Login();

        // Assert
        var challenge = Assert.IsType<ChallengeResult>(result);
        Assert.Contains(SpotifyAuthenticationDefaults.AuthenticationScheme, challenge.AuthenticationSchemes);
    }

    [Fact]
    public void Login_WithShowDialog_SetsShowDialogItemOnProperties()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var props = new AuthenticationProperties();
        signInManager
            .ConfigureExternalAuthenticationProperties(
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string?>())
            .Returns(props);

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = controller.Login(showDialog: true);

        // Assert
        var challenge = Assert.IsType<ChallengeResult>(result);
        Assert.Equal("true", challenge.Properties?.Items["show_dialog"]);
    }

    [Fact]
    public async Task ExternalLoginCallback_FirstTimeSignIn_CreatesUserPersistsLoginAndSignsIn()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var info = BuildExternalLoginInfo();

        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>()).Returns(info);
        userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            .Returns((ApplicationUser?)null);
        userManager.CreateAsync(Arg.Any<ApplicationUser>())
            .Returns(IdentityResult.Success);
        userManager.AddLoginAsync(Arg.Any<ApplicationUser>(), info)
            .Returns(IdentityResult.Success);

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.ExternalLoginCallback();

        // Assert
        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/", redirect.Url);
        await signInManager.Received(1).SignInAsync(Arg.Any<ApplicationUser>(), isPersistent: true);
    }

    [Fact]
    public async Task ExternalLoginCallback_ReturningUser_UpdatesProfileAndSignsIn()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var info = BuildExternalLoginInfo();
        var existingUser = new ApplicationUser { UserName = "spotify-user-id" };

        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>()).Returns(info);
        userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            .Returns(existingUser);
        userManager.UpdateAsync(existingUser).Returns(IdentityResult.Success);

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.ExternalLoginCallback();

        // Assert
        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/", redirect.Url);
        await userManager.Received(1).UpdateAsync(existingUser);
        await signInManager.Received(1).SignInAsync(existingUser, isPersistent: true);
    }

    [Fact]
    public async Task ExternalLoginCallback_WithReturnUrl_RedirectsToReturnUrl()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var info = BuildExternalLoginInfo();

        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>()).Returns(info);
        userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            .Returns((ApplicationUser?)null);
        userManager.CreateAsync(Arg.Any<ApplicationUser>())
            .Returns(IdentityResult.Success);
        userManager.AddLoginAsync(Arg.Any<ApplicationUser>(), info)
            .Returns(IdentityResult.Success);

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.ExternalLoginCallback(returnUrl: "/forums");

        // Assert
        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/forums", redirect.Url);
    }

    // =======================================================================
    // UC-01 — Sign In with Spotify: Exceptions
    // =======================================================================

    [Fact]
    public async Task ExternalLoginCallback_WhenInfoIsNull_RedirectsToAccessDenied()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>())
            .Returns((ExternalLoginInfo?)null);

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.ExternalLoginCallback();

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(AuthController.AccessDenied), redirect.ActionName);
    }

    [Fact]
    public async Task ExternalLoginCallback_WhenCreateUserFails_RedirectsToAccessDenied()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var info = BuildExternalLoginInfo();

        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>()).Returns(info);
        userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            .Returns((ApplicationUser?)null);
        userManager.CreateAsync(Arg.Any<ApplicationUser>())
            .Returns(IdentityResult.Failed(new IdentityError { Description = "Create failed" }));

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.ExternalLoginCallback();

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(AuthController.AccessDenied), redirect.ActionName);
    }

    // =======================================================================
    // UC-01 — Sign In with Spotify: Errors (dependency failures)
    // =======================================================================

    [Fact]
    public async Task ExternalLoginCallback_WhenAddLoginFails_RedirectsToAccessDenied()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var info = BuildExternalLoginInfo();

        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>()).Returns(info);
        userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            .Returns((ApplicationUser?)null);
        userManager.CreateAsync(Arg.Any<ApplicationUser>())
            .Returns(IdentityResult.Success);
        userManager.AddLoginAsync(Arg.Any<ApplicationUser>(), info)
            .Returns(IdentityResult.Failed(new IdentityError { Description = "AddLogin failed" }));

        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.ExternalLoginCallback();

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(AuthController.AccessDenied), redirect.ActionName);
    }

    // =======================================================================
    // UC-01 — Sign In with Spotify: Alternative behavior
    // =======================================================================

    [Fact]
    public void AccessDenied_WhenCalled_ReturnsView()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var controller = BuildController(signInManager, userManager);

        // Act
        var result = controller.AccessDenied();

        // Assert
        Assert.IsType<ViewResult>(result);
    }

    [Fact]
    public async Task ExternalLoginCallback_FirstTimeSignIn_SetsDisplayNameAndSpotifyIdFromClaims()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var info = BuildExternalLoginInfo(spotifyId: "sp-123", name: "Wave Rider", email: "rider@example.com");

        signInManager.GetExternalLoginInfoAsync(Arg.Any<string?>()).Returns(info);
        userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey)
            .Returns((ApplicationUser?)null);

        ApplicationUser? capturedUser = null;
        userManager.CreateAsync(Arg.Do<ApplicationUser>(u => capturedUser = u))
            .Returns(IdentityResult.Success);
        userManager.AddLoginAsync(Arg.Any<ApplicationUser>(), info)
            .Returns(IdentityResult.Success);

        var controller = BuildController(signInManager, userManager);

        // Act
        await controller.ExternalLoginCallback();

        // Assert
        Assert.NotNull(capturedUser);
        Assert.Equal("Wave Rider", capturedUser.DisplayName);
        Assert.Equal("sp-123", capturedUser.SpotifyId);
    }

    // =======================================================================
    // UC-02 — Sign Out: Expected behavior
    // =======================================================================

    [Fact]
    public async Task Logout_WhenCalled_SignsOutAndRedirectsToHome()
    {
        // Arrange
        var userManager = BuildUserManager();
        var signInManager = BuildSignInManager(userManager);
        var controller = BuildController(signInManager, userManager);

        // Act
        var result = await controller.Logout();

        // Assert
        await signInManager.Received(1).SignOutAsync();
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);
    }
}
