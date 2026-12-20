using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class PredictionBoard
{
    public required List<Match> Matches { get; init; }
    public required Dictionary<int, ProjectedMatch> Projection { get; init; }
    public required Dictionary<int, Prediction> Predictions { get; init; }
}

public sealed class PredictionService(
    AppDbContext db,
    BracketProjectionService projectionService,
    PointsService points,
    ILogger<PredictionService> logger)
{
    public async Task<PredictionBoard> GetBoardAsync(
        int tournamentId,
        int? userId,
        IReadOnlyDictionary<int, int>? draft = null)
    {
        var matches = await db.Matches
            .AsNoTracking()
            .Where(m => m.TournamentId == tournamentId)
            .Include(m => m.TeamA)
            .Include(m => m.TeamB)
            .Include(m => m.WinnerTeam)
            .OrderBy(m => m.BracketSide)
            .ThenBy(m => m.Round)
            .ThenBy(m => m.MatchNumber)
            .ToListAsync();

        var predictions = new Dictionary<int, Prediction>();
        if (userId is int id)
        {
            var rows = await db.Predictions
                .AsNoTracking()
                .Where(p => p.UserId == id && p.Match.TournamentId == tournamentId)
                .ToListAsync();
            predictions = rows.ToDictionary(p => p.MatchId);
        }

        var picks = predictions.Values
            .Where(p => p.Status == PredictionStatus.Active)
            .ToDictionary(p => p.MatchId, p => p.PredictedWinnerTeamId);

        if (draft is not null)
        {
            foreach (var (matchId, winnerId) in draft)
            {
                if (!picks.ContainsKey(matchId))
                    picks[matchId] = winnerId;
            }
        }

        return new PredictionBoard
        {
            Matches = matches,
            Projection = projectionService.Project(matches, picks).ToDictionary(k => k.Key, v => v.Value),
            Predictions = predictions
        };
    }

    public async Task<(bool Ok, string? Error, int Awarded)> SavePredictionsAsync(
        int userId,
        int tournamentId,
        IReadOnlyDictionary<int, int> draft)
    {
        if (draft.Count == 0) return (false, "predictions.noneSelected", 0);

        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound", 0);
        if (tournament.Status == TournamentStatus.Finished || !tournament.PredictionsOpen)
            return (false, "tournament.predictionsClosed", 0);

        var matches = await db.Matches
            .Where(m => m.TournamentId == tournamentId)
            .ToListAsync();
        var matchById = matches.ToDictionary(m => m.Id);

        var existing = await db.Predictions
            .Where(p => p.UserId == userId && p.Match.TournamentId == tournamentId)
            .ToDictionaryAsync(p => p.MatchId);

        var picks = existing.Values
            .Where(p => p.Status == PredictionStatus.Active)
            .ToDictionary(p => p.MatchId, p => p.PredictedWinnerTeamId);

        foreach (var (matchId, winnerId) in draft)
        {
            if (!existing.TryGetValue(matchId, out var old) ||
                old.Status == PredictionStatus.Reset)
            {
                picks[matchId] = winnerId;
            }
        }

        var projection = projectionService.Project(matches, picks);
        var now = DateTime.UtcNow;
        var basePoints = await points.GetSettingAsync(PointKeys.BasePrediction, 20);

        // Validate everything before writing anything.
        foreach (var (matchId, winnerId) in draft)
        {
            if (!matchById.TryGetValue(matchId, out var match))
                return (false, "error.matchNotFound", 0);

            if (existing.TryGetValue(matchId, out var old) &&
                old.Status is PredictionStatus.Active or PredictionStatus.Scored)
                continue;

            if (match.Status is MatchStatus.Completed or MatchStatus.Cancelled)
                return (false, "error.matchClosed", 0);
            if (match.ScheduledAt is DateTime scheduled && scheduled <= now)
                return (false, "error.matchClosed", 0);

            var projected = projection[matchId];
            if (!projected.BothKnown)
                return (false, "predictions.tbd", 0);
            if (winnerId != projected.TeamAId && winnerId != projected.TeamBId)
                return (false, "error.invalidSelection", 0);
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var awardedTotal = 0;

            foreach (var (matchId, winnerId) in draft)
            {
                if (existing.TryGetValue(matchId, out var old) &&
                    old.Status is PredictionStatus.Active or PredictionStatus.Scored)
                    continue;

                var projected = projection[matchId];
                if (!projected.BothKnown) continue;

                Prediction prediction;
                if (existing.TryGetValue(matchId, out old))
                {
                    prediction = old;
                }
                else
                {
                    prediction = new Prediction
                    {
                        UserId = userId,
                        MatchId = matchId
                    };
                    db.Predictions.Add(prediction);
                }

                prediction.PredictedWinnerTeamId = winnerId;
                prediction.PredictedTeamAId = projected.TeamAId;
                prediction.PredictedTeamBId = projected.TeamBId;
                prediction.Status = PredictionStatus.Active;
                prediction.IsCorrect = null;
                prediction.CorrectPointsAwarded = 0;
                prediction.ConfirmedAt = now;
                prediction.UpdatedAt = now;

                await db.SaveChangesAsync();

                if (prediction.BasePointsAwarded == 0 && basePoints > 0)
                {
                    var awarded = await points.TryAwardAsync(
                        userId,
                        basePoints,
                        PointReason.PredictionBase,
                        $"Base points for prediction #{prediction.Id}",
                        $"prediction-base-{prediction.Id}",
                        "Prediction",
                        prediction.Id);
                    if (awarded)
                    {
                        prediction.BasePointsAwarded = basePoints;
                        awardedTotal += basePoints;
                        await db.SaveChangesAsync();
                    }
                }
            }

            await transaction.CommitAsync();
            logger.LogInformation("User {UserId} confirmed {Count} predictions in tournament {TournamentId}, awarded {Points} base points",
                userId, draft.Count, tournamentId, awardedTotal);
            return (true, null, awardedTotal);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            logger.LogError(ex, "Failed to save predictions for user {UserId}", userId);
            return (false, "error.generic", 0);
        }
    }

    /// <summary>
    /// Resets active predictions whose predicted participants no longer match the real bracket.
    /// Downstream predictions of a reset prediction are reset as well.
    /// Base points are intentionally kept.
    /// </summary>
    public async Task<int> ResetBrokenPredictionsAsync(int tournamentId)
    {
        var matches = await db.Matches
            .Where(m => m.TournamentId == tournamentId)
            .ToListAsync();
        var matchById = matches.ToDictionary(m => m.Id);

        var targets = new Dictionary<int, List<int>>();
        foreach (var match in matches)
        {
            if (match.NextMatchId is int next)
            {
                if (!targets.TryGetValue(match.Id, out var list)) targets[match.Id] = list = [];
                list.Add(next);
            }

            if (match.LoserNextMatchId is int loserNext)
            {
                if (!targets.TryGetValue(match.Id, out var list)) targets[match.Id] = list = [];
                list.Add(loserNext);
            }
        }

        var active = await db.Predictions
            .Where(p => p.Match.TournamentId == tournamentId && p.Status == PredictionStatus.Active)
            .ToListAsync();
        var byUserMatch = active.ToDictionary(p => (p.UserId, p.MatchId));

        var toReset = new HashSet<(int UserId, int MatchId)>();
        var queue = new Queue<(int UserId, int MatchId)>();

        foreach (var prediction in active)
        {
            if (!matchById.TryGetValue(prediction.MatchId, out var match)) continue;
            if (prediction.PredictedTeamAId is null || prediction.PredictedTeamBId is null) continue;

            var predictedSet = new HashSet<int>
            {
                prediction.PredictedTeamAId.Value,
                prediction.PredictedTeamBId.Value
            };

            var broken = false;
            if (match.TeamAId is int actualA && !predictedSet.Contains(actualA)) broken = true;
            if (match.TeamBId is int actualB && !predictedSet.Contains(actualB)) broken = true;

            if (match.TeamAId is not null && match.TeamBId is not null)
            {
                var actualSet = new HashSet<int> { match.TeamAId.Value, match.TeamBId.Value };
                if (!actualSet.SetEquals(predictedSet)) broken = true;
            }

            if (match.Status == MatchStatus.Completed && match.ScoreA is null && match.ScoreB is null)
                broken = true;

            if (broken && toReset.Add((prediction.UserId, prediction.MatchId)))
                queue.Enqueue((prediction.UserId, prediction.MatchId));
        }

        while (queue.Count > 0)
        {
            var (userId, matchId) = queue.Dequeue();
            if (!targets.TryGetValue(matchId, out var nextMatches)) continue;

            foreach (var nextMatchId in nextMatches)
            {
                if (byUserMatch.TryGetValue((userId, nextMatchId), out var downstream) &&
                    toReset.Add((userId, nextMatchId)))
                {
                    queue.Enqueue((userId, nextMatchId));
                }
            }
        }

        if (toReset.Count == 0) return 0;

        foreach (var (userId, matchId) in toReset)
        {
            if (byUserMatch.TryGetValue((userId, matchId), out var prediction))
            {
                prediction.Status = PredictionStatus.Reset;
                prediction.UpdatedAt = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Reset {Count} broken predictions in tournament {TournamentId}", toReset.Count, tournamentId);
        return toReset.Count;
    }

    public async Task<List<Prediction>> GetUserPredictionsAsync(int userId, int tournamentId) =>
        await db.Predictions
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.Match.TournamentId == tournamentId)
            .ToListAsync();

    public async Task<Dictionary<int, int>> GetActivePicksAsync(int userId, int tournamentId) =>
        await db.Predictions
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.Match.TournamentId == tournamentId &&
                        p.Status == PredictionStatus.Active)
            .ToDictionaryAsync(p => p.MatchId, p => p.PredictedWinnerTeamId);
}
