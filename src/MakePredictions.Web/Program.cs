using System.Globalization;
using System.Security.Claims;
using MakePredictions.Web.Components;
using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<ServerAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp => sp.GetRequiredService<ServerAuthenticationStateProvider>());

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
    var connectionString = builder.Configuration.GetConnectionString("Default") ?? "Data Source=predictions.db";
    if (provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase) ||
        provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase) ||
        provider.Equals("Npgsql", StringComparison.OrdinalIgnoreCase))
    {
        options.UseNpgsql(connectionString);
    }
    else
    {
        options.UseSqlite(connectionString);
    }

    // Migrations are generated with the production (PostgreSQL) provider and are
    // intentionally shared with SQLite for local development, so the provider-specific
    // model-diff warning is expected.
    options.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
}, ServiceLifetime.Transient);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "mp.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/login";
        options.AccessDeniedPath = "/access-denied";
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "mp.antiforgery";
    options.HeaderName = "X-CSRF-TOKEN";
});
builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<PasswordHasher<AppUser>>();
var externalAuthBaseUrl = builder.Configuration["ExternalAuth:BaseUrl"];
if (!string.IsNullOrWhiteSpace(externalAuthBaseUrl))
{
    builder.Services.AddHttpClient<IExternalAuthProvider, HttpExternalAuthProvider>(client =>
        client.BaseAddress = new Uri(externalAuthBaseUrl));
}
else
{
    builder.Services.AddSingleton<IExternalAuthProvider, DevExternalAuthProvider>();
}
builder.Services.AddSingleton<BracketProjectionService>();

var configuredUploads = builder.Configuration["Storage:UploadsPath"];
var uploadsPath = string.IsNullOrWhiteSpace(configuredUploads)
    ? Path.Combine(builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot"), "uploads")
    : configuredUploads;
uploadsPath = Path.GetFullPath(uploadsPath);
Directory.CreateDirectory(uploadsPath);
builder.Services.AddSingleton(new StorageOptions { UploadsPath = uploadsPath });
builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();

builder.Services.AddScoped<LanguageService>();
builder.Services.AddScoped<UserState>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<PointsService>();
builder.Services.AddScoped<PredictionService>();
builder.Services.AddScoped<BracketService>();
builder.Services.AddScoped<TeamService>();
builder.Services.AddScoped<TournamentService>();
builder.Services.AddScoped<RewardService>();
builder.Services.AddScoped<StreamService>();
builder.Services.AddScoped<AdminService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

app.UseMiddleware<LanguageMiddleware>();
app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads",
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.MapPost("/auth/login", async (HttpContext context, IAntiforgery antiforgery, AuthService auth) =>
{
    if (!await ValidateAntiforgeryAsync(context, antiforgery))
        return Results.Redirect("/login?error=csrf");

    var form = await context.Request.ReadFormAsync();
    var username = form["username"].ToString();
    var password = form["password"].ToString();
    var returnUrl = SafeLocalUrl(form["returnUrl"].ToString(), "/");

    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        return Results.Redirect($"/login?error=required&returnUrl={Uri.EscapeDataString(returnUrl)}");

    var user = await auth.ValidateCredentialsAsync(username, password);
    if (user is null)
        return Results.Redirect($"/login?error=invalid&returnUrl={Uri.EscapeDataString(returnUrl)}");

    await context.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        AuthService.CreatePrincipal(user),
        new AuthenticationProperties { IsPersistent = true });
    return Results.LocalRedirect(returnUrl);
});

app.MapPost("/auth/register", async (HttpContext context, IAntiforgery antiforgery, AuthService auth) =>
{
    if (!await ValidateAntiforgeryAsync(context, antiforgery))
        return Results.Redirect("/register?error=csrf");

    var form = await context.Request.ReadFormAsync();
    var username = form["username"].ToString();
    var password = form["password"].ToString();
    var nickname = form["nickname"].ToString();
    var email = form["email"].ToString();
    var language = context.Request.Cookies["lang"] ?? "ru";

    var (user, error) = await auth.RegisterAsync(username, password, nickname, email, language);
    if (user is null)
        return Results.Redirect($"/register?error={Uri.EscapeDataString(error ?? "auth.error.generic")}");

    await context.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        AuthService.CreatePrincipal(user),
        new AuthenticationProperties { IsPersistent = true });
    return Results.LocalRedirect("/");
});

app.MapPost("/auth/logout", async (HttpContext context, IAntiforgery antiforgery) =>
{
    if (!await ValidateAntiforgeryAsync(context, antiforgery))
        return Results.Redirect("/");

    await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/");
});

app.MapGet("/culture/set", (HttpContext context, string? lang, string? redirect) =>
{
    var culture = lang == "en" ? "en" : "ru";
    context.Response.Cookies.Append("lang", culture, new CookieOptions
    {
        Expires = DateTimeOffset.UtcNow.AddYears(1),
        HttpOnly = false,
        SameSite = SameSiteMode.Lax,
        Secure = context.Request.IsHttps,
        IsEssential = true
    });

    var target = SafeLocalUrl(redirect, "/");
    return Results.LocalRedirect(target);
});

app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    utc = DateTime.UtcNow
}));

app.MapGet("/api/teams", async (TeamService teams) =>
{
    var (items, total) = await teams.GetPageAsync(1, 100);
    return Results.Ok(new { total, items = items.Select(t => new { t.Id, t.Name, t.Tag, t.LogoUrl }) });
});

app.MapGet("/api/tournaments", async (TournamentService tournaments) =>
{
    var items = await tournaments.GetAllAsync();
    return Results.Ok(items.Select(t => new
    {
        t.Id,
        t.Title,
        t.StartDate,
        t.EndDate,
        t.Status,
        t.Format,
        t.TeamCount,
        t.PointsForCorrectPrediction
    }));
});

app.MapGet("/api/tournaments/{id:int}/bracket", async (int id, AppDbContext db) =>
{
    var matches = await db.Matches
        .AsNoTracking()
        .Where(m => m.TournamentId == id)
        .OrderBy(m => m.BracketSide).ThenBy(m => m.Round).ThenBy(m => m.MatchNumber)
        .Select(m => new
        {
            m.Id,
            m.BracketSide,
            m.Round,
            m.MatchNumber,
            m.TeamAId,
            m.TeamBId,
            m.WinnerTeamId,
            m.ScoreA,
            m.ScoreB,
            m.Status,
            m.ScheduledAt
        })
        .ToListAsync();
    return Results.Ok(matches);
});

app.MapGet("/api/me", async (UserState users) =>
{
    var user = await users.GetAsync();
    return user is null
        ? Results.Unauthorized()
        : Results.Ok(new
        {
            user.Id,
            user.Username,
            user.Nickname,
            Role = user.Role.ToString(),
            user.PointsBalance
        });
});

// Migrate and seed on startup. Both are configurable for production.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (app.Configuration.GetValue("Database:AutoMigrate", true))
        await db.Database.MigrateAsync();

    if (app.Configuration.GetValue("Seed:Enabled", true))
        await DbSeeder.SeedAsync(scope.ServiceProvider);
}

app.Run();

static async Task<bool> ValidateAntiforgeryAsync(HttpContext context, IAntiforgery antiforgery)
{
    try
    {
        await antiforgery.ValidateRequestAsync(context);
        return true;
    }
    catch (AntiforgeryValidationException)
    {
        return false;
    }
}

static string SafeLocalUrl(string? value, string fallback)
{
    if (string.IsNullOrWhiteSpace(value)) return fallback;
    if (!value.StartsWith('/') || value.StartsWith("//") || value.StartsWith("/\\")) return fallback;
    return value;
}

public partial class Program;
