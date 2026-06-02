using System.Security.Claims;
using AspNet.Security.OAuth.Spotify;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Wavelengths.Core.Identity;

namespace Wavelengths.Features.Auth;

public class AuthController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AuthController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null, bool showDialog = false)
    {
        var redirectUrl = Url.Action(nameof(ExternalLoginCallback), "Auth", new { returnUrl });
        var properties = _signInManager.ConfigureExternalAuthenticationProperties(
            SpotifyAuthenticationDefaults.AuthenticationScheme, redirectUrl);
        if (showDialog)
            properties.Items["show_dialog"] = "true";
        return Challenge(properties, SpotifyAuthenticationDefaults.AuthenticationScheme);
    }

    [HttpGet]
    public async Task<IActionResult> ExternalLoginCallback(string? returnUrl = null)
    {
        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info is null)
            return RedirectToAction(nameof(AccessDenied));

        var existingUser = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        if (existingUser is not null)
        {
            await UpdateProfileAsync(existingUser, info);
            await SaveTokensAsync(existingUser, info);
            await _signInManager.SignInAsync(existingUser, isPersistent: true);
            return LocalRedirect(returnUrl ?? "/");
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        var spotifyId = info.Principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var displayName = info.Principal.FindFirstValue(ClaimTypes.Name) ?? email;

        var newUser = new ApplicationUser
        {
            UserName = spotifyId,
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
            SpotifyId = spotifyId,
        };

        var createResult = await _userManager.CreateAsync(newUser);
        if (!createResult.Succeeded)
            return RedirectToAction(nameof(AccessDenied));

        var addLoginResult = await _userManager.AddLoginAsync(newUser, info);
        if (!addLoginResult.Succeeded)
            return RedirectToAction(nameof(AccessDenied));

        await SaveTokensAsync(newUser, info);
        await _signInManager.SignInAsync(newUser, isPersistent: true);
        return LocalRedirect(returnUrl ?? "/");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    private async Task SaveTokensAsync(ApplicationUser user, ExternalLoginInfo info)
    {
        if (info.AuthenticationTokens is null) return;
        foreach (var token in info.AuthenticationTokens)
            await _userManager.SetAuthenticationTokenAsync(user, info.LoginProvider, token.Name, token.Value);
    }

    private async Task UpdateProfileAsync(ApplicationUser user, ExternalLoginInfo info)
    {
        var displayName = info.Principal.FindFirstValue(ClaimTypes.Name);
        var spotifyId = info.Principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!string.IsNullOrWhiteSpace(displayName))
            user.DisplayName = displayName;
        if (!string.IsNullOrWhiteSpace(spotifyId))
            user.SpotifyId = spotifyId;

        await _userManager.UpdateAsync(user);
    }
}
