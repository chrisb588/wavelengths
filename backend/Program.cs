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
            options.Scope.Add("user-read-private");
            options.Scope.Add("user-read-email");
            options.Scope.Add("user-read-currently-playing");
            options.Scope.Add("user-top-read");
            options.AccessDeniedPath = "/Auth/AccessDenied";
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

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
