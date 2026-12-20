using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class PointsService(AppDbContext db, UserState userState, ILogger<PointsService> logger)
{
    public async Task<int> GetSettingAsync(string key, int fallback)
    {
        var setting = await db.PointSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key);
        return setting?.Value ?? fallback;
    }

    public async Task<Dictionary<string, int>> GetAllSettingsAsync()
    {
        var settings = await db.PointSettings.AsNoTracking().ToListAsync();
        return settings.ToDictionary(s => s.Key, s => s.Value);
    }

    public async Task SaveSettingsAsync(IReadOnlyDictionary<string, int> values)
    {
        foreach (var (key, value) in values)
        {
            if (value < 0) throw new InvalidOperationException("validation.points");
            var setting = await db.PointSettings.FirstOrDefaultAsync(s => s.Key == key);
            if (setting is null)
            {
                setting = new PointSetting { Key = key, Value = value };
                db.PointSettings.Add(setting);
            }
            else
            {
                setting.Value = value;
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Adds points and writes a transaction. The optional idempotency key makes the operation safe to retry.
    /// Returns false when a transaction with the same key already exists.
    /// </summary>
    public async Task<bool> TryAwardAsync(
        int userId,
        int amount,
        PointReason reason,
        string description,
        string? idempotencyKey = null,
        string? referenceType = null,
        int? referenceId = null)
    {
        if (amount == 0) return false;

        if (idempotencyKey is not null && await db.PointTransactions.AnyAsync(t => t.IdempotencyKey == idempotencyKey))
            return false;

        var ownsTransaction = db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await db.Database.BeginTransactionAsync() : null;
        try
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId)
                ?? throw new InvalidOperationException("User not found.");

            user.PointsBalance += amount;
            db.PointTransactions.Add(new PointTransaction
            {
                UserId = userId,
                Amount = amount,
                Reason = reason,
                Description = description,
                IdempotencyKey = idempotencyKey,
                ReferenceType = referenceType,
                ReferenceId = referenceId,
                CreatedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            if (transaction is not null) await transaction.CommitAsync();

            logger.LogInformation("Awarded {Amount} points to user {UserId} for {Reason} ({Description})",
                amount, userId, reason, description);
            userState.Invalidate();
            return true;
        }
        catch (DbUpdateException ex) when (idempotencyKey is not null && ownsTransaction)
        {
            if (transaction is not null) await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            logger.LogDebug(ex, "Idempotent award {Key} already exists", idempotencyKey);
            return false;
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task AwardAsync(
        int userId,
        int amount,
        PointReason reason,
        string description,
        string? idempotencyKey = null,
        string? referenceType = null,
        int? referenceId = null)
    {
        await TryAwardAsync(userId, amount, reason, description, idempotencyKey, referenceType, referenceId);
    }

    public async Task<(IReadOnlyList<PointTransaction> Items, int Total)> GetHistoryAsync(
        int userId, int page, int pageSize = 20)
    {
        page = Math.Max(1, page);
        var query = db.PointTransactions.AsNoTracking().Where(t => t.UserId == userId);
        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return (items, total);
    }

    public async Task<(IReadOnlyList<PointTransaction> Items, int Total)> GetAllHistoryAsync(
        int page, int pageSize = 20)
    {
        page = Math.Max(1, page);
        var query = db.PointTransactions.AsNoTracking().Include(t => t.User);
        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return (items, total);
    }
}
