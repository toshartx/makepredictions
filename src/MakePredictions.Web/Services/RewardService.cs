using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public enum RewardUiState
{
    Locked,
    Available,
    Requested,
    Issued,
    Rejected
}

public sealed class RewardChainItem
{
    public required Reward Reward { get; init; }
    public RewardRequest? Request { get; init; }
    public RewardUiState State { get; init; }
}

public sealed class RewardService(AppDbContext db, ILogger<RewardService> logger)
{
    public async Task<List<Reward>> GetAllAsync() =>
        await db.Rewards.AsNoTracking().OrderBy(r => r.OrderIndex).ThenBy(r => r.RequiredPoints).ToListAsync();

    public async Task<Reward?> GetAsync(int id) =>
        await db.Rewards.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id);

    public async Task<(bool Ok, string? Error, Reward? Reward)> SaveAsync(
        int? id, string title, string imageUrl, int quantity, int requiredPoints)
    {
        title = title.Trim();
        if (string.IsNullOrWhiteSpace(title)) return (false, "validation.required", null);
        if (quantity <= 0) return (false, "validation.rewardQuantity", null);
        if (requiredPoints <= 0) return (false, "validation.rewardThreshold", null);

        var all = await db.Rewards.OrderBy(r => r.OrderIndex).ToListAsync();
        Reward? existing = null;
        int orderIndex;
        if (id is int rewardId)
        {
            existing = all.FirstOrDefault(r => r.Id == rewardId);
            if (existing is null) return (false, "error.rewardNotFound", null);
            orderIndex = existing.OrderIndex;
        }
        else
        {
            orderIndex = all.Count == 0 ? 1 : all.Max(r => r.OrderIndex) + 1;
        }

        var effectiveImage = !string.IsNullOrWhiteSpace(imageUrl) ? imageUrl : existing?.ImageUrl;
        if (string.IsNullOrWhiteSpace(effectiveImage)) return (false, "validation.required", null);

        var others = all.Where(r => existing is null || r.Id != existing.Id).ToList();
        var prev = others.Where(r => r.OrderIndex < orderIndex)
            .OrderByDescending(r => r.OrderIndex).FirstOrDefault();
        var next = others.Where(r => r.OrderIndex > orderIndex)
            .OrderBy(r => r.OrderIndex).FirstOrDefault();

        if (prev is not null && requiredPoints <= prev.RequiredPoints)
            return (false, "admin.rewards.validation", null);
        if (next is not null && requiredPoints >= next.RequiredPoints)
            return (false, "admin.rewards.validation", null);

        var reward = existing;
        if (reward is null)
        {
            reward = new Reward
            {
                OrderIndex = orderIndex,
                CreatedAt = DateTime.UtcNow
            };
            db.Rewards.Add(reward);
        }

        reward.Title = title;
        reward.ImageUrl = effectiveImage;
        reward.Quantity = quantity;
        reward.RequiredPoints = requiredPoints;

        await db.SaveChangesAsync();
        return (true, null, reward);
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var reward = await db.Rewards.FirstOrDefaultAsync(r => r.Id == id);
        if (reward is null) return (false, "error.rewardNotFound");
        if (await db.RewardRequests.AnyAsync(r => r.RewardId == id))
            return (false, "admin.rewards.inUse");

        db.Rewards.Remove(reward);
        await db.SaveChangesAsync();

        // Keep the chain dense so future threshold validation stays predictable.
        var rest = await db.Rewards.OrderBy(r => r.OrderIndex).ToListAsync();
        for (var i = 0; i < rest.Count; i++) rest[i].OrderIndex = i + 1;
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<List<RewardChainItem>> GetChainForUserAsync(int userId)
    {
        var rewards = await GetAllAsync();
        var requests = await db.RewardRequests.AsNoTracking()
            .Where(r => r.UserId == userId)
            .ToListAsync();
        var byReward = requests.GroupBy(r => r.RewardId).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.RequestedAt).First());
        var balance = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.PointsBalance).FirstOrDefaultAsync();

        return rewards.Select(reward =>
        {
            byReward.TryGetValue(reward.Id, out var request);
            var state = request?.Status switch
            {
                RewardRequestStatus.Requested => RewardUiState.Requested,
                RewardRequestStatus.Issued => RewardUiState.Issued,
                RewardRequestStatus.Rejected => RewardUiState.Rejected,
                _ => balance >= reward.RequiredPoints ? RewardUiState.Available : RewardUiState.Locked
            };

            return new RewardChainItem
            {
                Reward = reward,
                Request = request,
                State = state
            };
        }).ToList();
    }

    public async Task<(bool Ok, string? Error)> RequestRewardAsync(int userId, int rewardId)
    {
        var reward = await db.Rewards.FirstOrDefaultAsync(r => r.Id == rewardId);
        if (reward is null) return (false, "error.rewardNotFound");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user is null) return (false, "error.userNotFound");

        if (await db.RewardRequests.AnyAsync(r => r.UserId == userId && r.RewardId == rewardId))
            return (false, "error.rewardRequested");

        if (user.PointsBalance < reward.RequiredPoints)
            return (false, "error.rewardLocked");

        db.RewardRequests.Add(new RewardRequest
        {
            UserId = userId,
            RewardId = rewardId,
            Status = RewardRequestStatus.Requested,
            RequestedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        logger.LogInformation("User {UserId} requested reward {RewardId} ({Title})", userId, rewardId, reward.Title);
        return (true, null);
    }

    public async Task<(IReadOnlyList<RewardRequest> Items, int Total)> GetRequestsAsync(
        int page, int pageSize = 15, RewardRequestStatus? status = null)
    {
        page = Math.Max(1, page);
        var query = db.RewardRequests.AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Reward)
            .AsQueryable();
        if (status is not null) query = query.Where(r => r.Status == status);
        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(r => r.RequestedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return (items, total);
    }

    public async Task<(bool Ok, string? Error)> UpdateRequestStatusAsync(
        int requestId, RewardRequestStatus status, string? comment = null)
    {
        var request = await db.RewardRequests.FirstOrDefaultAsync(r => r.Id == requestId);
        if (request is null) return (false, "error.requestNotFound");

        request.Status = status;
        request.IssuedAt = status == RewardRequestStatus.Issued ? DateTime.UtcNow : null;
        request.AdminComment = string.IsNullOrWhiteSpace(comment) ? request.AdminComment : comment.Trim();
        await db.SaveChangesAsync();
        logger.LogInformation("Reward request {RequestId} moved to {Status}", requestId, status);
        return (true, null);
    }
}
