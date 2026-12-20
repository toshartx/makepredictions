using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class BracketService(
    AppDbContext db,
    PointsService points,
    PredictionService predictions,
    ILogger<BracketService> logger)
{
    private sealed class Blueprint
    {
        public BracketSide Side { get; init; }
        public int Round { get; init; }
        public int Number { get; init; }
        public Match? Entity { get; set; }
        public int? SeedA { get; set; }
        public int? SeedB { get; set; }
        public (BracketSide Side, int Round, int Number)? Next { get; set; }
        public MatchSlot? NextSlot { get; set; }
        public (BracketSide Side, int Round, int Number)? LoserNext { get; set; }
        public MatchSlot? LoserNextSlot { get; set; }
        public DateTime? ScheduledAt { get; set; }
    }

    public async Task<(bool Ok, string? Error)> GenerateAsync(int tournamentId)
    {
        var tournament = await db.Tournaments
            .Include(t => t.TournamentTeams)
            .FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound");
        if (tournament.Status != TournamentStatus.Planned) return (false, "error.bracketLocked");

        var teams = tournament.TournamentTeams.OrderBy(t => t.Seed).ToList();
        if (teams.Count < 2) return (false, "admin.tournaments.noTeams");
        if (teams.Count != tournament.TeamCount)
            return (false, $"admin.tournaments.teamCountMismatch|{tournament.TeamCount}");

        var size = NextPowerOfTwo(teams.Count);
        var rounds = (int)Math.Log2(size);

        var blueprints = BuildBlueprints(tournament, size, rounds);

        // Remove the previous bracket. Self-references must be cleared first.
        var oldMatchIds = await db.Matches
            .Where(m => m.TournamentId == tournamentId)
            .Select(m => m.Id)
            .ToListAsync();
        if (oldMatchIds.Count > 0)
        {
            await db.Predictions.Where(p => oldMatchIds.Contains(p.MatchId)).ExecuteDeleteAsync();
            await db.Matches.Where(m => m.TournamentId == tournamentId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.NextMatchId, (int?)null)
                    .SetProperty(m => m.LoserNextMatchId, (int?)null));
            await db.Matches.Where(m => m.TournamentId == tournamentId).ExecuteDeleteAsync();
        }

        await db.TournamentRoundSettings.Where(r => r.TournamentId == tournamentId).ExecuteDeleteAsync();

        foreach (var b in blueprints)
        {
            b.Entity = new Match
            {
                TournamentId = tournamentId,
                BracketSide = b.Side,
                Round = b.Round,
                MatchNumber = b.Number,
                Status = MatchStatus.Pending,
                ScheduledAt = b.ScheduledAt
            };
            db.Matches.Add(b.Entity);
        }

        await db.SaveChangesAsync();

        var lookup = blueprints.ToDictionary(b => (b.Side, b.Round, b.Number));
        var teamBySeed = teams.ToDictionary(t => t.Seed, t => t.TeamId);

        foreach (var b in blueprints)
        {
            if (b.Next is { } next && lookup.TryGetValue(next, out var nextBp))
            {
                b.Entity!.NextMatchId = nextBp.Entity!.Id;
                b.Entity.NextMatchSlot = b.NextSlot;
            }

            if (b.LoserNext is { } loserNext && lookup.TryGetValue(loserNext, out var loserBp))
            {
                b.Entity!.LoserNextMatchId = loserBp.Entity!.Id;
                b.Entity.LoserNextMatchSlot = b.LoserNextSlot;
            }

            if (b.Side == BracketSide.Upper && b.Round == 1)
            {
                if (b.SeedA is int seedA && teamBySeed.TryGetValue(seedA, out var teamA))
                    b.Entity!.TeamAId = teamA;
                if (b.SeedB is int seedB && teamBySeed.TryGetValue(seedB, out var teamB))
                    b.Entity!.TeamBId = teamB;
            }
        }

        foreach (var group in blueprints
                     .GroupBy(b => (b.Side, b.Round)))
        {
            var pointsValue = tournament.PointsForCorrectPrediction;
            db.TournamentRoundSettings.Add(new TournamentRoundSetting
            {
                TournamentId = tournamentId,
                BracketSide = group.Key.Side,
                Round = group.Key.Round,
                Points = pointsValue
            });
        }

        tournament.PredictionsOpen = false;
        tournament.BracketGeneratedAt = DateTime.UtcNow;
        tournament.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        await ResolveAsync(tournamentId);
        logger.LogInformation("Generated {Format} bracket for tournament {TournamentId}: {Matches} matches",
            tournament.Format, tournamentId, blueprints.Count);

        return (true, null);
    }

    private List<Blueprint> BuildBlueprints(Tournament tournament, int size, int rounds)
    {
        var list = new List<Blueprint>();
        var seedOrder = SeedOrder(size);

        Blueprint Add(BracketSide side, int round, int number, DateTime? scheduledAt)
        {
            var bp = new Blueprint
            {
                Side = side,
                Round = round,
                Number = number,
                ScheduledAt = scheduledAt
            };
            list.Add(bp);
            return bp;
        }

        DateTime ScheduleForRound(int round)
        {
            var date = tournament.StartDate.AddDays(Math.Max(0, round - 1));
            if (date > tournament.EndDate) date = tournament.EndDate;
            return DateTime.SpecifyKind(date, DateTimeKind.Utc);
        }

        // Upper bracket.
        for (var round = 1; round <= rounds; round++)
        {
            var count = size >> round;
            for (var number = 1; number <= count; number++)
            {
                var bp = Add(BracketSide.Upper, round, number, ScheduleForRound(round));
                if (round == 1)
                {
                    bp.SeedA = seedOrder[(number - 1) * 2];
                    bp.SeedB = seedOrder[(number - 1) * 2 + 1];
                }

                if (round < rounds)
                {
                    bp.Next = (BracketSide.Upper, round + 1, (number + 1) / 2);
                    bp.NextSlot = number % 2 == 1 ? MatchSlot.A : MatchSlot.B;
                }
            }
        }

        if (tournament.Format == TournamentFormat.SingleElimination)
        {
            return list;
        }

        if (rounds == 1)
        {
            var final = Add(BracketSide.GrandFinal, 1, 1, ScheduleForRound(2));
            var upper = list.Single(b => b.Side == BracketSide.Upper);
            upper.Next = (BracketSide.GrandFinal, 1, 1);
            upper.NextSlot = MatchSlot.A;
            upper.LoserNext = (BracketSide.GrandFinal, 1, 1);
            upper.LoserNextSlot = MatchSlot.B;
            _ = final;
            return list;
        }

        // Lower bracket rounds: 1..2*(rounds-1).
        var lowerRounds = 2 * (rounds - 1);
        for (var round = 1; round <= lowerRounds; round++)
        {
            var count = size / (1 << ((round + 1) / 2 + 1));
            if (count < 1) count = 1;
            for (var number = 1; number <= count; number++)
            {
                var bp = Add(BracketSide.Lower, round, number, ScheduleForRound((round + 1) / 2 + 1));

                if (round == lowerRounds)
                {
                    bp.Next = (BracketSide.GrandFinal, 1, 1);
                    bp.NextSlot = MatchSlot.B;
                }
                else if (round % 2 == 1)
                {
                    bp.Next = (BracketSide.Lower, round + 1, number);
                    bp.NextSlot = MatchSlot.A;
                }
                else
                {
                    bp.Next = (BracketSide.Lower, round + 1, (number + 1) / 2);
                    bp.NextSlot = number % 2 == 1 ? MatchSlot.A : MatchSlot.B;
                }
            }
        }

        var grandFinal = Add(BracketSide.GrandFinal, 1, 1,
            DateTime.SpecifyKind(tournament.EndDate > tournament.StartDate ? tournament.EndDate : tournament.StartDate.AddDays(rounds), DateTimeKind.Utc));

        // Upper winners and losers.
        foreach (var upper in list.Where(b => b.Side == BracketSide.Upper))
        {
            if (upper.Round == rounds)
            {
                upper.Next = (BracketSide.GrandFinal, 1, 1);
                upper.NextSlot = MatchSlot.A;
            }

            if (upper.Round == 1)
            {
                upper.LoserNext = (BracketSide.Lower, 1, (upper.Number + 1) / 2);
                upper.LoserNextSlot = upper.Number % 2 == 1 ? MatchSlot.A : MatchSlot.B;
            }
            else
            {
                var lowerRound = 2 * upper.Round - 2;
                upper.LoserNext = (BracketSide.Lower, lowerRound, upper.Number);
                upper.LoserNextSlot = MatchSlot.B;
            }
        }

        _ = grandFinal;
        return list;
    }

    private static int NextPowerOfTwo(int value)
    {
        var result = 2;
        while (result < value) result <<= 1;
        return result;
    }

    private static int[] SeedOrder(int size)
    {
        var order = new List<int> { 1, 2 };
        while (order.Count < size)
        {
            var next = new List<int>(order.Count * 2);
            var sum = order.Count * 2 + 1;
            foreach (var seed in order)
            {
                next.Add(seed);
                next.Add(sum - seed);
            }
            order = next;
        }

        return order.Take(size).ToArray();
    }

    public async Task ResolveAsync(int tournamentId)
    {
        var matches = await db.Matches
            .Where(m => m.TournamentId == tournamentId)
            .OrderBy(m => m.BracketSide)
            .ThenBy(m => m.Round)
            .ThenBy(m => m.MatchNumber)
            .ToListAsync();

        var changed = true;
        var guard = 0;
        while (changed && guard++ < matches.Count + 5)
        {
            changed = false;
            foreach (var match in matches)
            {
                if (match.Status is MatchStatus.Completed or MatchStatus.Cancelled) continue;

                var sources = new List<(Match Source, MatchSlot Slot, bool IsLoser)>();
                foreach (var source in matches)
                {
                    if (source.NextMatchId == match.Id && source.NextMatchSlot is MatchSlot slot)
                        sources.Add((source, slot, false));
                    if (source.LoserNextMatchId == match.Id && source.LoserNextMatchSlot is MatchSlot loserSlot)
                        sources.Add((source, loserSlot, true));
                }

                foreach (var (source, slot, isLoser) in sources)
                {
                    if (source.Status is not (MatchStatus.Completed or MatchStatus.Cancelled)) continue;

                    int? team = null;
                    if (source.Status == MatchStatus.Completed && source.WinnerTeamId is int winnerId)
                    {
                        if (isLoser)
                        {
                            team = source.TeamAId == winnerId ? source.TeamBId : source.TeamAId;
                        }
                        else
                        {
                            team = winnerId;
                        }
                    }

                    if (team is null) continue;

                    if (slot == MatchSlot.A)
                    {
                        if (match.TeamAId is null) match.TeamAId = team;
                        else if (match.TeamAId != team)
                            logger.LogWarning("Bracket slot conflict in match {MatchId} slot A: {Existing} vs {Incoming}", match.Id, match.TeamAId, team);
                    }
                    else
                    {
                        if (match.TeamBId is null) match.TeamBId = team;
                        else if (match.TeamBId != team)
                            logger.LogWarning("Bracket slot conflict in match {MatchId} slot B: {Existing} vs {Incoming}", match.Id, match.TeamBId, team);
                    }
                }

                var allSourcesResolved = sources.Count == 0 ||
                                         sources.All(s => s.Source.Status is MatchStatus.Completed or MatchStatus.Cancelled);
                var teamCount = (match.TeamAId is null ? 0 : 1) + (match.TeamBId is null ? 0 : 1);

                if (teamCount == 2)
                {
                    if (match.Status != MatchStatus.Ready)
                    {
                        match.Status = MatchStatus.Ready;
                        changed = true;
                    }
                }
                else if (allSourcesResolved)
                {
                    if (teamCount == 1)
                    {
                        match.WinnerTeamId = match.TeamAId ?? match.TeamBId;
                        match.Status = MatchStatus.Completed;
                        match.CompletedAt = DateTime.UtcNow;
                        match.ScoreA = null;
                        match.ScoreB = null;
                        changed = true;
                        logger.LogInformation("Match {MatchId} advanced as a bye", match.Id);
                    }
                    else
                    {
                        match.Status = MatchStatus.Cancelled;
                        match.CompletedAt = DateTime.UtcNow;
                        changed = true;
                    }
                }
                else if (match.Status == MatchStatus.Ready && teamCount < 2)
                {
                    match.Status = MatchStatus.Pending;
                    changed = true;
                }
            }

            if (changed) await db.SaveChangesAsync();
        }
    }

    public async Task<(bool Ok, string? Error)> SetResultAsync(int matchId, int scoreA, int scoreB)
    {
        if (scoreA < 0 || scoreB < 0 || scoreA == scoreB)
            return (false, "validation.score");

        await using var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var match = await db.Matches
                .Include(m => m.Tournament)
                .FirstOrDefaultAsync(m => m.Id == matchId);
            if (match is null) return (false, "error.matchNotFound");
            if (match.Status is MatchStatus.Completed or MatchStatus.Cancelled)
                return (false, "error.matchClosed");
            if (match.TeamAId is null || match.TeamBId is null)
                return (false, "error.matchNotReady");

            match.ScoreA = scoreA;
            match.ScoreB = scoreB;
            match.WinnerTeamId = scoreA > scoreB ? match.TeamAId : match.TeamBId;
            match.Status = MatchStatus.Completed;
            match.CompletedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();

            await ResolveAsync(match.TournamentId);
            await ScorePredictionsAsync(match);
            await predictions.ResetBrokenPredictionsAsync(match.TournamentId);
            await transaction.CommitAsync();

            logger.LogInformation("Result saved for match {MatchId}: {ScoreA}-{ScoreB}, winner {WinnerId}",
                match.Id, scoreA, scoreB, match.WinnerTeamId);
            return (true, null);
        }
        catch
        {
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task ScorePredictionsAsync(Match match)
    {
        var roundPoints = await GetRoundPointsAsync(match.TournamentId);
        var pointsForCorrect = EffectivePoints(match.Tournament, match, roundPoints);
        var matchPredictions = await db.Predictions
            .Where(p => p.MatchId == match.Id && p.Status == PredictionStatus.Active)
            .ToListAsync();

        foreach (var prediction in matchPredictions)
        {
            prediction.IsCorrect = prediction.PredictedWinnerTeamId == match.WinnerTeamId;
            prediction.Status = PredictionStatus.Scored;
            prediction.UpdatedAt = DateTime.UtcNow;
            prediction.CorrectPointsAwarded = 0;

            if (prediction.IsCorrect == true && pointsForCorrect > 0)
            {
                var awarded = await points.TryAwardAsync(
                    prediction.UserId,
                    pointsForCorrect,
                    PointReason.PredictionCorrect,
                    $"Correct prediction for match #{match.Id}",
                    $"prediction-correct-{prediction.Id}",
                    "Prediction",
                    prediction.Id);
                if (awarded) prediction.CorrectPointsAwarded = pointsForCorrect;
            }
        }

        await db.SaveChangesAsync();
    }

    public async Task<Dictionary<(BracketSide Side, int Round), int>> GetRoundPointsAsync(int tournamentId)
    {
        return await db.TournamentRoundSettings
            .AsNoTracking()
            .Where(r => r.TournamentId == tournamentId)
            .ToDictionaryAsync(r => (r.BracketSide, r.Round), r => r.Points);
    }

    public static int EffectivePoints(
        Tournament tournament,
        Match match,
        IReadOnlyDictionary<(BracketSide Side, int Round), int> roundPoints)
    {
        if (match.PointsForCorrectPrediction is int matchPoints) return matchPoints;
        if (roundPoints.TryGetValue((match.BracketSide, match.Round), out var roundValue)) return roundValue;
        return tournament.PointsForCorrectPrediction;
    }

    public async Task<Match?> GetMatchAsync(int matchId) =>
        await db.Matches.AsNoTracking().FirstOrDefaultAsync(m => m.Id == matchId);
}
