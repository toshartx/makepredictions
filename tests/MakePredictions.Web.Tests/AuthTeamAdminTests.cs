using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.JSInterop;
using Moq;
using Xunit;

namespace MakePredictions.Web.Tests;

public class AuthTeamAdminTests
{
    [Fact]
    public async Task Auth_Register_Login_And_UpdateNickname_Work()
    {
        using var env = new TestDb();
        var auth = env.NewAuth();

        var (user, error) = await auth.RegisterAsync("New_User", "secret1", "Nick", "a@b.c", "en");
        Assert.Null(error);
        Assert.NotNull(user);
        Assert.Equal(UserRole.Player, user!.Role);
        Assert.Equal("en", user.PreferredLanguage);

        var validated = await auth.ValidateCredentialsAsync(" NEW_USER ", "secret1");
        Assert.NotNull(validated);
        Assert.Null(await auth.ValidateCredentialsAsync("new_user", "wrong"));
        Assert.Null(await auth.ValidateCredentialsAsync("", "secret1"));

        await auth.UpdateNicknameAsync(user.Id, "Updated");
        Assert.Equal("Updated", (await env.Db.Users.FindAsync(user.Id))!.Nickname);
        await Assert.ThrowsAsync<ArgumentException>(() => auth.UpdateNicknameAsync(user.Id, "x"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => auth.UpdateNicknameAsync(999, "Valid"));

        var principal = AuthService.CreatePrincipal(user);
        Assert.True(principal.Identity!.IsAuthenticated);
        Assert.Equal(user.Id.ToString(), principal.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("new_user", AuthService.NormalizeUsername(user.Username));
    }

    [Theory]
    [InlineData("", "secret1", "Nick", "auth.error.usernameInvalid")]
    [InlineData("ab", "secret1", "Nick", "auth.error.usernameInvalid")]
    [InlineData("valid", "123", "Nick", "auth.error.passwordInvalid")]
    [InlineData("valid", "secret1", "N", "auth.error.nicknameInvalid")]
    public async Task Auth_Register_Validation_ReturnsErrorKey(string username, string password, string nickname, string expected)
    {
        using var env = new TestDb();
        var (user, error) = await env.NewAuth().RegisterAsync(username, password, nickname, null, "ru");
        Assert.Null(user);
        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task Auth_Register_DuplicateUsername_IsRejected()
    {
        using var env = new TestDb();
        var auth = env.NewAuth();
        await auth.RegisterAsync("player", "secret1", "Nick", null, "ru");
        var (user, error) = await auth.RegisterAsync("PLAYER", "secret1", "Nick2", null, "ru");
        Assert.Null(user);
        Assert.Equal("auth.error.usernameTaken", error);
    }

    [Fact]
    public async Task UserState_ResolvesFromAuthState_AndRequiresRoles()
    {
        using var env = new TestDb();
        var player = env.AddUser("p1");
        var provider = new FakeAuthStateProvider
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, player.Id.ToString())], "test"))
        };
        var state = new UserState(env.Db, provider, new HttpContextAccessor());
        var changed = 0;
        state.Changed += () => changed++;
        Assert.True(await state.IsAuthenticatedAsync());
        Assert.Equal(player.Id, await state.GetIdAsync());
        Assert.False(await state.IsAdminAsync());
        Assert.NotNull(await state.RequireAsync());
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => state.RequireAdminAsync());
        state.Invalidate();
        Assert.Equal(1, changed);

        provider.User = new ClaimsPrincipal(new ClaimsIdentity());
        var anon = new UserState(env.Db, provider, new HttpContextAccessor());
        Assert.Null(await anon.GetAsync());
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => anon.RequireAsync());

        provider.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "bad")], "test"));
        Assert.Null(await new UserState(env.Db, provider, new HttpContextAccessor()).GetAsync());
    }

    [Fact]
    public async Task Admin_Stats_Search_And_LastAdminProtection()
    {
        using var env = new TestDb();
        var admin = env.AddUser("admin", role: UserRole.Admin);
        var player = env.AddUser("player");
        env.AddTeam("Alpha", "ALP");
        env.AddTournament();
        var adminService = env.NewAdmin();

        var stats = await adminService.GetStatsAsync();
        Assert.Equal(1, stats.Teams);
        Assert.Equal(1, stats.Tournaments);
        Assert.Equal(2, stats.Users);
        Assert.Equal(1, stats.Admins);

        Assert.Single(await adminService.SearchUsersAsync("player"));
        Assert.Equal(2, (await adminService.SearchUsersAsync(null)).Count);

        var (ok, error) = await adminService.SetRoleAsync(player.Id, UserRole.Admin, admin.Id);
        Assert.True(ok);
        Assert.Null(error);
        Assert.True((await adminService.SetRoleAsync(player.Id, UserRole.Admin, admin.Id)).Ok);
        Assert.Equal("admin.users.lastAdmin", (await adminService.SetRoleAsync(admin.Id, UserRole.Player, admin.Id)).Error);
        Assert.Equal("error.userNotFound", (await adminService.SetRoleAsync(999, UserRole.Player, admin.Id)).Error);
        Assert.True((await adminService.SetRoleAsync(admin.Id, UserRole.Player, player.Id)).Ok);
    }

    [Fact]
    public async Task Teams_Crud_Validation_Search_Page_And_Delete()
    {
        using var env = new TestDb();
        var teams = env.NewTeams();
        Assert.Equal("validation.required", (await teams.SaveAsync(null, " ", "AB", "/l.svg", "", "")).Error);
        Assert.Equal("validation.tag", (await teams.SaveAsync(null, "Name", "A", "/l.svg", "", "")).Error);
        Assert.Equal("admin.teams.logoRequired", (await teams.SaveAsync(null, "Name", "AB", "", "", "")).Error);

        var (ok, _, team) = await teams.SaveAsync(null, " Alpha ", "ab", "/l.svg", " roster ", " desc ");
        Assert.True(ok);
        Assert.Equal("AB", team!.Tag);
        Assert.Equal("validation.uniqueTag", (await teams.SaveAsync(null, "Beta", "AB", "/l.svg", "", "")).Error);
        Assert.Equal("error.teamNotFound", (await teams.SaveAsync(999, "Beta", "CD", "/l.svg", "", "")).Error);

        var updated = await teams.SaveAsync(team.Id, "Alpha 2", "AB", "", "r2", "d2");
        Assert.True(updated.Ok);
        Assert.Equal("Alpha 2", updated.Team!.Name);

        for (var i = 0; i < 9; i++) env.AddTeam($"Other {i}", $"O{i}");
        var page = await teams.GetPageAsync(2, 8, "Other");
        Assert.Single(page.Items);
        Assert.Equal(9, page.Total);
        Assert.Equal(10, (await teams.GetAllAsync()).Count);
        Assert.NotNull(await teams.GetAsync(team.Id));
        Assert.NotNull(await teams.GetPublicAsync(team.Id));

        var tournament = env.AddTournament();
        env.Db.TournamentTeams.Add(new TournamentTeam { TournamentId = tournament.Id, TeamId = team.Id, Seed = 1 });
        env.Db.SaveChanges();
        Assert.Equal("error.teamInUse", (await teams.DeleteAsync(team.Id)).Error);
        Assert.Equal("error.teamNotFound", (await teams.DeleteAsync(999)).Error);

        var free = await teams.SaveAsync(null, "Free", "FR", "/l.svg", "", "");
        Assert.True((await teams.DeleteAsync(free.Team!.Id)).Ok);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{\"externalId\":\"42\",\"nickname\":\"Tank\",\"email\":\"t@e.st\"}", "42", "Tank")]
    [InlineData(HttpStatusCode.Unauthorized, "{}", null, null)]
    [InlineData(HttpStatusCode.OK, "{\"provider\":\"game\",\"externalId\":\"\",\"nickname\":\"\"}", null, null)]
    public async Task HttpExternalAuthProvider_MapsResponse_UsingStubHandler(HttpStatusCode status, string body, string? externalId, string? nickname)
    {
        string? seenPath = null;
        var handler = new StubHandler(async req =>
        {
            seenPath = req.RequestUri!.AbsolutePath;
            var payload = JsonDocument.Parse(await req.Content!.ReadAsStringAsync());
            Assert.Equal("tok", payload.RootElement.GetProperty("token").GetString());
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        });
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://auth.test/") };
        var provider = new HttpExternalAuthProvider(client);

        var user = await provider.AuthenticateAsync("tok");

        Assert.Equal("/auth/verify", seenPath);
        if (externalId is null)
        {
            Assert.Null(user);
        }
        else
        {
            Assert.Equal(externalId, user!.ExternalId);
            Assert.Equal(nickname, user.Nickname);
            Assert.Equal(provider.Name, user.Provider);
        }
        Assert.Null(await provider.AuthenticateAsync(" "));
    }

    [Fact]
    public async Task Localization_Switch_Format_And_Middleware_DetectLanguage()
    {
        var js = new Mock<IJSRuntime>();
        var lang = new LanguageService(js.Object);
        var changed = 0;
        lang.Changed += () => changed++;
        Assert.Equal("ru", lang.Culture);
        Assert.False(lang.IsEnglish);
        Assert.NotEmpty(lang["nav.home"]);
        Assert.Contains("1", lang.Format("predictions.summary", 1));
        Assert.Equal("missing.key", Strings.Get("missing.key", "en"));
        lang.Set("en");
        Assert.Equal("en", lang.Culture);
        Assert.True(lang.IsEnglish);
        lang.Set("en");
        Assert.Equal(1, changed);
        lang.Set("xx");
        Assert.Equal("ru", lang.Culture);
        Assert.Equal("en", LanguageService.NormalizeCulture("en"));
        Assert.Equal("ru", LanguageService.NormalizeCulture(null));
        Assert.Equal("en-US", LanguageService.ToCultureInfo("en").Name);
        lang.Initialize(null);
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers.AcceptLanguage = "en-US";
        lang.Initialize(ctx);
        Assert.Equal("en", lang.Culture);
        ctx.Request.Headers.Cookie = "lang=ru";
        lang.Initialize(ctx);
        Assert.Equal("ru", lang.Culture);

        var http = new DefaultHttpContext();
        http.Request.Headers.AcceptLanguage = "en-GB";
        var middleware = new LanguageMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(http);
        Assert.Equal("en", http.Response.Headers.ContentLanguage.ToString());
        Assert.Contains("lang=en", http.Response.Headers.SetCookie.ToString());
    }

    [Fact]
    public async Task LocalFileStorage_Saves_Validates_And_Deletes()
    {
        using var env = new TestDb();
        var storage = new LocalFileStorage(new StorageOptions { UploadsPath = env.UploadsDir }, Microsoft.Extensions.Logging.Abstractions.NullLogger<LocalFileStorage>.Instance);
        var bad = new FakeBrowserFile("file.txt", 10);
        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.SaveImageAsync(bad, "teams"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => storage.SaveImageAsync(new FakeBrowserFile("a.png", 0), "teams"));

        var url = await storage.SaveImageAsync(new FakeBrowserFile("logo.PNG", 4), "teams/../x");
        Assert.StartsWith("/uploads/teams/x/", url);
        var full = Path.Combine(env.UploadsDir, "teams", "x", Path.GetFileName(url));
        Assert.True(File.Exists(full));
        await storage.DeleteAsync(url);
        Assert.False(File.Exists(full));
        await storage.DeleteAsync(null);
        await storage.DeleteAsync("/other/file.png");
        await storage.DeleteAsync("/uploads/../../outside.png");
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => handler(request);
    }

    private sealed class FakeBrowserFile(string name, long size) : Microsoft.AspNetCore.Components.Forms.IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.UtcNow;
        public long Size => size;
        public string ContentType => "image/png";
        public System.IO.Stream OpenReadStream(long maxAllowedSize, CancellationToken cancellationToken = default) => new MemoryStream([1, 2, 3, 4]);
    }
}
