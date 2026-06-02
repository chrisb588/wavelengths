using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Data;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// MVC with feature-first view discovery (see FeatureViewLocationExpander).
builder.Services.AddControllersWithViews();
builder.Services.Configure<RazorViewEngineOptions>(options =>
{
    options.ViewLocationExpanders.Add(new FeatureViewLocationExpander());
});

// EF Core + SQLite.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// ASP.NET Core Identity (cookie-based) backed by EF Core.
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

// Adds DisplayName to the application cookie claims so views can display it.
builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>,
    ApplicationUserClaimsPrincipalFactory>();

// Ensures the HTTP→HTTPS redirect targets port 7281 (the dev HTTPS port from
// launchSettings.json) rather than the default 443, which is never open locally.
builder.Services.AddHttpsRedirection(options =>
{
    options.HttpsPort = builder.Configuration.GetValue<int?>("HttpsRedirection:Port") ?? 7281;
});

// Spotify Web API client used by the Profiles feature for live data.
builder.Services.AddHttpClient<Wavelengths.Core.Services.ISpotifyService, Wavelengths.Core.Services.SpotifyService>(client =>
{
    client.BaseAddress = new Uri("https://api.spotify.com/v1/");
});

// Real-time chat transport. Hubs get mapped as the Chat feature is built.
builder.Services.AddSignalR();

// Spotify OAuth is only wired up when credentials are present, so the app still
// runs out of the box before any secrets are set. See SETUP.md to configure it.
var spotifyClientId = builder.Configuration["Spotify:ClientId"];
var spotifyClientSecret = builder.Configuration["Spotify:ClientSecret"];
if (!string.IsNullOrWhiteSpace(spotifyClientId) && !string.IsNullOrWhiteSpace(spotifyClientSecret))
{
    builder.Services.AddAuthentication()
        .AddSpotify(options =>
        {
            options.ClientId = spotifyClientId;
            options.ClientSecret = spotifyClientSecret;
            options.SaveTokens = true;
            options.UsePkce = true;
            options.Scope.Add("user-read-private");
            options.Scope.Add("user-read-email");
            options.Scope.Add("user-read-currently-playing");
            options.Scope.Add("user-top-read");
            options.AccessDeniedPath = "/Auth/AccessDenied";
            // show_dialog=true is passed via AuthenticationProperties when the caller
            // explicitly wants Spotify to prompt account selection (e.g. after a failure).
            options.Events.OnRedirectToAuthorizationEndpoint = ctx =>
            {
                var uri = ctx.Properties.Items.TryGetValue("show_dialog", out var flag) && flag == "true"
                    ? ctx.RedirectUri + "&show_dialog=true"
                    : ctx.RedirectUri;
                ctx.Response.Redirect(uri);
                return Task.CompletedTask;
            };
            options.Events.OnRemoteFailure = ctx =>
            {
                ctx.Response.Redirect("/Auth/AccessDenied");
                ctx.HandleResponse();
                return Task.CompletedTask;
            };
        });
}

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapHub<Wavelengths.Features.Forums.ChatHub>("/hubs/chat");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
