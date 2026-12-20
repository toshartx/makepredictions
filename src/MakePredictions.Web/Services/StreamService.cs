using Stream = MakePredictions.Web.Data.Stream;
using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class StreamService(
    AppDbContext db,
    PointsService points,
    ILogger<StreamService> logger)
{
    public async Task<List<Stream>> GetAllAsync() =>
        await db.Streams.AsNoTracking().Include(s => s.Tournament).OrderByDescending(s => s.CreatedAt).ToListAsync();

    public async Task<List<Stream>> GetActiveAsync() =>
        await db.Streams.AsNoTracking().Include(s => s.Tournament)
            .Where(s => s.IsActive).OrderByDescending(s => s.CreatedAt).ToListAsync();

    public async Task<Stream?> GetAsync(int id) =>
        await db.Streams.AsNoTracking().Include(s => s.Tournament).FirstOrDefaultAsync(s => s.Id == id);

    public async Task<Stream?> GetActiveForTournamentAsync(int tournamentId) =>
        await db.Streams.AsNoTracking()
            .Where(s => s.TournamentId == tournamentId && s.IsActive)
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync();

    public async Task<(bool Ok, string? Error, Stream? Stream)> SaveAsync(
        int? id,
        string title,
        string embedUrl,
        int? tournamentId,
        bool isActive,
        int? pointsForView,
        int quizMin,
        int quizMax,
        int buttonMin,
        int buttonMax,
        int hoursMin,
        int hoursMax,
        int durationSeconds)
    {
        title = title.Trim();
        embedUrl = embedUrl.Trim();
        if (string.IsNullOrWhiteSpace(title)) return (false, "validation.required", null);
        if (!Uri.TryCreate(embedUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return (false, "validation.embedUrl", null);
        if (pointsForView is < 0) return (false, "validation.points", null);
        if (quizMin < 0 || quizMax < quizMin || buttonMin < 0 || buttonMax < buttonMin ||
            hoursMin <= 0 || hoursMax < hoursMin || durationSeconds <= 0)
            return (false, "error.validation", null);

        Stream stream;
        if (id is int streamId)
        {
            var existing = await db.Streams.FirstOrDefaultAsync(s => s.Id == streamId);
            if (existing is null) return (false, "error.streamNotFound", null);
            stream = existing;
        }
        else
        {
            stream = new Stream { CreatedAt = DateTime.UtcNow };
            db.Streams.Add(stream);
        }

        stream.Title = title;
        stream.EmbedUrl = embedUrl;
        stream.TournamentId = tournamentId;
        stream.IsActive = isActive;
        stream.PointsForView = pointsForView;
        stream.QuizCountMin = quizMin;
        stream.QuizCountMax = quizMax;
        stream.ButtonCountMin = buttonMin;
        stream.ButtonCountMax = buttonMax;
        stream.SessionHoursMin = hoursMin;
        stream.SessionHoursMax = hoursMax;
        stream.InteractionDurationSeconds = durationSeconds;

        await db.SaveChangesAsync();
        return (true, null, stream);
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var stream = await db.Streams.FirstOrDefaultAsync(s => s.Id == id);
        if (stream is null) return (false, "error.streamNotFound");
        db.Streams.Remove(stream);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<(int Awarded, bool AlreadyAwarded)> AwardViewAsync(int userId, int streamId)
    {
        var stream = await db.Streams.AsNoTracking().FirstOrDefaultAsync(s => s.Id == streamId);
        if (stream is null || !stream.IsActive) return (0, false);

        if (await db.StreamViews.AnyAsync(v => v.UserId == userId && v.StreamId == streamId))
            return (0, true);

        var amount = stream.PointsForView ?? await points.GetSettingAsync(PointKeys.StreamView, 10);
        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            db.StreamViews.Add(new StreamView
            {
                UserId = userId,
                StreamId = streamId,
                PointsAwarded = amount,
                AwardedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var awardedAmount = 0;
            if (amount > 0)
            {
                var awarded = await points.TryAwardAsync(
                    userId,
                    amount,
                    PointReason.StreamView,
                    $"Stream view: {stream.Title}",
                    $"stream-view-{userId}-{streamId}",
                    "Stream",
                    streamId);
                if (awarded) awardedAmount = amount;
            }

            await transaction.CommitAsync();
            logger.LogInformation("Stream {StreamId} viewed by user {UserId}, awarded {Amount}", streamId, userId, awardedAmount);
            return (awardedAmount, awardedAmount == 0 && amount > 0);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return (0, true);
        }
    }

    public async Task<List<Stream>> GetForTournamentAsync(int tournamentId) =>
        await db.Streams.AsNoTracking()
            .Where(s => s.TournamentId == tournamentId)
            .OrderByDescending(s => s.IsActive)
            .ThenByDescending(s => s.CreatedAt)
            .ToListAsync();
}
