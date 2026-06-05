using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Data;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Hosting platforms (Render, etc.) inject the listen port via PORT and require
// binding to 0.0.0.0. Locally PORT is unset, so launchSettings ports apply.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// MVC with feature-first view discovery (see FeatureViewLocationExpander).
builder.Services.AddControllersWithViews();
builder.Services.Configure<RazorViewEngineOptions>(options =>
{
    options.ViewLocationExpanders.Add(new FeatureViewLocationExpander());
});

// EF Core. Provider is inferred from the connection string: a postgres:// or
// postgresql:// URI uses Npgsql (production/Neon); anything else uses SQLite (local dev).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var useNpgsql = connectionString != null
    && (connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        || connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
        || connectionString.StartsWith("Host=", StringComparison.OrdinalIgnoreCase));
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (useNpgsql)
        options.UseNpgsql(NormalizePostgresConnectionString(connectionString));
    else
        options.UseSqlite(connectionString);
});

// Neon (and most hosted Postgres) hand out a libpq URI
// (postgresql://user:pass@host/db?sslmode=require), but Npgsql only accepts the
// keyword format (Host=...;Username=...). Convert a URI to keywords; pass any
// already-keyword string through untouched.
static string? NormalizePostgresConnectionString(string? raw)
{
    if (string.IsNullOrWhiteSpace(raw)
        || !(raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)))
        return raw;

    var uri = new Uri(raw);
    var userInfo = uri.UserInfo.Split(':', 2);
    var b = new Npgsql.NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
        Username = Uri.UnescapeDataString(userInfo[0]),
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
    };

    // Carry over query params (e.g. sslmode); skip ones Npgsql doesn't know
    // (e.g. Neon's channel_binding), which would otherwise throw.
    foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
    {
        var kv = pair.Split('=', 2);
        try { b[Uri.UnescapeDataString(kv[0])] = kv.Length > 1 ? Uri.UnescapeDataString(kv[1]) : ""; }
        catch (ArgumentException) { }
    }

    return b.ConnectionString;
}

// Persist Data Protection keys in the database so auth cookies / antiforgery /
// OAuth correlation survive container restarts and redeploys (see AppDbContext).
builder.Services.AddDataProtection().PersistKeysToDbContext<AppDbContext>();

// Behind a TLS-terminating proxy (Render) the original scheme arrives via
// X-Forwarded-Proto; honour it so HTTPS redirection, secure cookies, and OAuth
// callbacks see https. Only the single platform proxy is in front of us.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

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

// Apply the schema on startup: migrations for PostgreSQL (production), or build
// from the model for SQLite (local dev — no separate migration step needed).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsNpgsql())
        db.Database.Migrate();
    else
        db.Database.EnsureCreated();
}

// Must run before auth so the forwarded scheme is applied.
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    // Locally there is no TLS-terminating proxy, so redirect HTTP -> the dev HTTPS
    // port ourselves. In production the platform edge (Render) already enforces
    // HTTPS, and an in-container redirect would wrongly target the dev port and
    // could trip plain-HTTP health checks — so we rely on the edge + HSTS instead.
    app.UseHttpsRedirection();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapHub<Wavelengths.Features.Forums.ChatHub>("/hubs/chat");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
