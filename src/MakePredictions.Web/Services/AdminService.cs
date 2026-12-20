using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class DashboardStats
{
    public int Teams { get; init; }
    public int Tournaments { get; init; }
    public int Users { get; init; }
    public int Admins { get; init; }
    public int Rewards { get; init; }
    public int PendingRequests { get; init; }
    public int Streams { get; init; }
    public int Predictions { get; init; }
}

public sealed class AdminService(AppDbContext db, ILogger<AdminService> logger)
{
    public async Task<DashboardStats> GetStatsAsync()
    {
        return new DashboardStats
        {
            Teams = await db.Teams.CountAsync(),
            Tournaments = await db.Tournaments.CountAsync(),
            Users = await db.Users.CountAsync(),
            Admins = await db.Users.CountAsync(u => u.Role == UserRole.Admin),
            Rewards = await db.Rewards.CountAsync(),
            PendingRequests = await db.RewardRequests.CountAsync(r => r.Status == RewardRequestStatus.Requested),
            Streams = await db.Streams.CountAsync(),
            Predictions = await db.Predictions.CountAsync()
        };
    }

    public async Task<List<AppUser>> SearchUsersAsync(string? search = null)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(u => u.NormalizedUsername.Contains(term) ||
                                     u.Nickname.ToLower().Contains(term));
        }

        return await query
            .OrderByDescending(u => u.Role == UserRole.Admin)
            .ThenBy(u => u.Username)
            .Take(100)
            .ToListAsync();
    }

    public async Task<(bool Ok, string? Error)> SetRoleAsync(int userId, UserRole role, int currentAdminId)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return (false, "error.userNotFound");
        if (user.Role == role) return (true, null);

        if (user.Role == UserRole.Admin && role == UserRole.Player)
        {
            if (user.Id == currentAdminId)
                return (false, "admin.users.lastAdmin");
            var adminCount = await db.Users.CountAsync(u => u.Role == UserRole.Admin);
            if (adminCount <= 1)
                return (false, "admin.users.lastAdmin");
        }

        user.Role = role;
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} role changed to {Role} by admin {AdminId}", userId, role, currentAdminId);
        return (true, null);
    }
}
