using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.RegularExpressions;
using MakePredictions.Web.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class ExternalUser
{
    public required string Provider { get; init; }
    public required string ExternalId { get; init; }
    public required string Nickname { get; init; }
    public string? Email { get; init; }
}

/// <summary>
/// Abstraction for future game-account / OAuth sign-in. The dev implementation is intentionally a no-op.
/// </summary>
public interface IExternalAuthProvider
{
    string Name { get; }
    Task<ExternalUser?> AuthenticateAsync(string token, CancellationToken cancellationToken = default);
}

public sealed class DevExternalAuthProvider : IExternalAuthProvider
{
    public string Name => "game-account";

    public Task<ExternalUser?> AuthenticateAsync(string token, CancellationToken cancellationToken = default)
        => Task.FromResult<ExternalUser?>(null);
}

/// <summary>
/// HTTP implementation of <see cref="IExternalAuthProvider"/>: sends the token to the
/// configured auth service and maps a successful JSON response to <see cref="ExternalUser"/>.
/// </summary>
public sealed class HttpExternalAuthProvider(HttpClient http) : IExternalAuthProvider
{
    public string Name => "http";

    public async Task<ExternalUser?> AuthenticateAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        using var response = await http.PostAsJsonAsync("auth/verify", new { token }, cancellationToken);
        if (!response.IsSuccessStatusCode) return null;

        var payload = await response.Content.ReadFromJsonAsync<ExternalUserResponse>(cancellationToken);
        if (payload is null ||
            string.IsNullOrWhiteSpace(payload.ExternalId) ||
            string.IsNullOrWhiteSpace(payload.Nickname))
        {
            return null;
        }

        return new ExternalUser
        {
            Provider = string.IsNullOrWhiteSpace(payload.Provider) ? Name : payload.Provider,
            ExternalId = payload.ExternalId,
            Nickname = payload.Nickname,
            Email = payload.Email
        };
    }

    private sealed class ExternalUserResponse
    {
        public string? Provider { get; set; }
        public string? ExternalId { get; set; }
        public string? Nickname { get; set; }
        public string? Email { get; set; }
    }
}

public sealed class UserState(AppDbContext db, AuthenticationStateProvider authState, IHttpContextAccessor http)
{
    private AppUser? _user;
    private bool _loaded;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public event Action? Changed;

    public async Task<AppUser?> GetAsync()
    {
        if (_loaded) return _user;
        await _gate.WaitAsync();
        try
        {
            if (_loaded) return _user;

            var principal = await ResolvePrincipalAsync();
            if (principal?.Identity?.IsAuthenticated != true)
            {
                _loaded = true;
                return null;
            }

            var idValue = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idValue, out var id))
            {
                _loaded = true;
                return null;
            }

            _user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
            _loaded = true;
            return _user;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<int?> GetIdAsync() => (await GetAsync())?.Id;

    public async Task<bool> IsAuthenticatedAsync() => await GetAsync() is not null;

    public async Task<bool> IsAdminAsync()
    {
        var user = await GetAsync();
        return user?.Role == UserRole.Admin;
    }

    public async Task<AppUser?> RequireAsync()
    {
        var user = await GetAsync();
        if (user is null) throw new UnauthorizedAccessException("Authentication required.");
        return user;
    }

    public async Task<AppUser> RequireAdminAsync()
    {
        var user = await RequireAsync();
        if (user!.Role != UserRole.Admin) throw new ForbiddenAccessException("Administrator role required.");
        return user;
    }

    public void Invalidate()
    {
        _loaded = false;
        _user = null;
        Changed?.Invoke();
    }

    private async Task<ClaimsPrincipal?> ResolvePrincipalAsync()
    {
        try
        {
            var state = await authState.GetAuthenticationStateAsync();
            if (state.User.Identity?.IsAuthenticated == true)
                return state.User;
        }
        catch (InvalidOperationException)
        {
            // No auth state provider in some static SSR contexts; fall back to HttpContext.
        }

        var httpUser = http.HttpContext?.User;
        return httpUser?.Identity?.IsAuthenticated == true ? httpUser : null;
    }
}

public sealed class ForbiddenAccessException(string message) : Exception(message);

public sealed class AuthService(AppDbContext db, PasswordHasher<AppUser> hasher, IExternalAuthProvider externalAuth)
{
    private static readonly Regex UsernameRegex = new("^[A-Za-z0-9_-]{3,32}$", RegexOptions.Compiled);

    public IExternalAuthProvider ExternalAuth => externalAuth;

    public async Task<AppUser?> ValidateCredentialsAsync(string username, string password)
    {
        var normalized = NormalizeUsername(username);
        if (string.IsNullOrWhiteSpace(normalized)) return null;

        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedUsername == normalized);
        if (user is null) return null;

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public async Task<(AppUser? User, string? ErrorKey)> RegisterAsync(
        string username, string password, string nickname, string? email, string language)
    {
        var normalized = NormalizeUsername(username);
        if (!UsernameRegex.IsMatch(username.Trim()))
            return (null, "auth.error.usernameInvalid");

        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
            return (null, "auth.error.passwordInvalid");

        nickname = nickname.Trim();
        if (nickname.Length is < 2 or > 32)
            return (null, "auth.error.nicknameInvalid");

        if (await db.Users.AnyAsync(u => u.NormalizedUsername == normalized))
            return (null, "auth.error.usernameTaken");

        var user = new AppUser
        {
            Username = username.Trim(),
            NormalizedUsername = normalized,
            Nickname = nickname,
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            Role = UserRole.Player,
            PreferredLanguage = LanguageService.NormalizeCulture(language),
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return (user, null);
    }

    public async Task UpdateNicknameAsync(int userId, string nickname)
    {
        nickname = nickname.Trim();
        if (nickname.Length is < 2 or > 32)
            throw new ArgumentException("Nickname must be 2–32 characters.", nameof(nickname));

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new InvalidOperationException("User not found.");
        user.Nickname = nickname;
        await db.SaveChangesAsync();
    }

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();

    public static ClaimsPrincipal CreatePrincipal(AppUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.Role.ToString()),
            new("nickname", user.Nickname)
        };
        var identity = new ClaimsIdentity(claims, "Cookies");
        return new ClaimsPrincipal(identity);
    }
}
