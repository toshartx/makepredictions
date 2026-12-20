using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class TournamentService(AppDbContext db, ILogger<TournamentService> logger)
{
    public async Task<List<Tournament>> GetAllAsync(bool includeFinished = true)
    {
        var query = db.Tournaments.AsNoTracking().AsQueryable();
        if (!includeFinished) query = query.Where(t => t.Status != TournamentStatus.Finished);
        return await query
            .OrderBy(t => t.Status == TournamentStatus.Ongoing ? 0 : t.Status == TournamentStatus.Planned ? 1 : 2)
            .ThenBy(t => t.StartDate)
            .ToListAsync();
    }

    public async Task<Tournament?> GetAsync(int id) =>
        await db.Tournaments.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);

    public async Task<Tournament?> GetFullAsync(int id) =>
        await db.Tournaments
            .AsNoTracking()
            .Include(t => t.TournamentTeams).ThenInclude(tt => tt.Team)
            .Include(t => t.Streams)
            .FirstOrDefaultAsync(t => t.Id == id);

    public async Task<(bool Ok, string? Error, Tournament? Tournament)> SaveAsync(
        int? id,
        string title,
        string description,
        DateTime startDate,
        DateTime endDate,
        StageType stageType,
        TournamentFormat format,
        int teamCount,
        int pointsForCorrect,
        int? groupCount,
        GroupFormat? groupFormat,
        int? playoffTeamCount,
        TournamentFormat? playoffFormat)
    {
        title = title.Trim();
        if (string.IsNullOrWhiteSpace(title)) return (false, "validation.required", null);
        if (endDate <= startDate) return (false, "validation.dateRange", null);
        if (teamCount is < 2 or > 64) return (false, "validation.teamCount", null);
        if (pointsForCorrect < 0) return (false, "validation.points", null);

        Tournament tournament;
        if (id is int tournamentId)
        {
            var existing = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
            if (existing is null) return (false, "error.tournamentNotFound", null);
            tournament = existing;
        }
        else
        {
            tournament = new Tournament { CreatedAt = DateTime.UtcNow };
            db.Tournaments.Add(tournament);
        }

        var structuralChange = tournament.Id != 0 &&
                               (tournament.TeamCount != teamCount ||
                                tournament.Format != format ||
                                tournament.StageType != stageType);

        tournament.Title = title;
        tournament.Description = description.Trim();
        tournament.StartDate = DateTime.SpecifyKind(startDate, DateTimeKind.Utc);
        tournament.EndDate = DateTime.SpecifyKind(endDate, DateTimeKind.Utc);
        tournament.StageType = stageType;
        tournament.Format = format;
        tournament.TeamCount = teamCount;
        tournament.PointsForCorrectPrediction = pointsForCorrect;
        tournament.GroupCount = groupCount;
        tournament.GroupFormat = groupFormat;
        tournament.PlayoffTeamCount = playoffTeamCount;
        tournament.PlayoffFormat = playoffFormat;
        tournament.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        if (structuralChange && tournament.Status == TournamentStatus.Planned)
        {
            await ClearBracketAsync(tournament.Id);
            logger.LogInformation("Cleared bracket for tournament {TournamentId} after structural change", tournament.Id);
        }

        return (true, null, tournament);
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == id);
        if (tournament is null) return (false, "error.tournamentNotFound");

        var matchIds = await db.Matches.Where(m => m.TournamentId == id).Select(m => m.Id).ToListAsync();
        await db.Predictions.Where(p => matchIds.Contains(p.MatchId)).ExecuteDeleteAsync();
        await db.Matches.Where(m => m.TournamentId == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.NextMatchId, (int?)null)
                .SetProperty(m => m.LoserNextMatchId, (int?)null));
        await db.Matches.Where(m => m.TournamentId == id).ExecuteDeleteAsync();
        db.Tournaments.Remove(tournament);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task ClearBracketAsync(int tournamentId)
    {
        var matchIds = await db.Matches.Where(m => m.TournamentId == tournamentId).Select(m => m.Id).ToListAsync();
        if (matchIds.Count > 0)
        {
            await db.Predictions.Where(p => matchIds.Contains(p.MatchId)).ExecuteDeleteAsync();
            await db.Matches.Where(m => m.TournamentId == tournamentId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(m => m.NextMatchId, (int?)null)
                    .SetProperty(m => m.LoserNextMatchId, (int?)null));
            await db.Matches.Where(m => m.TournamentId == tournamentId).ExecuteDeleteAsync();
        }

        await db.TournamentRoundSettings.Where(r => r.TournamentId == tournamentId).ExecuteDeleteAsync();
        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is not null)
        {
            tournament.BracketGeneratedAt = null;
            tournament.PredictionsOpen = false;
            tournament.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
    }

    public async Task<(bool Ok, string? Error)> AddTeamAsync(int tournamentId, int teamId)
    {
        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound");
        if (tournament.Status != TournamentStatus.Planned) return (false, "error.bracketLocked");
        if (await db.TournamentTeams.AnyAsync(t => t.TournamentId == tournamentId && t.TeamId == teamId))
            return (false, "error.duplicate");

        var nextSeed = await db.TournamentTeams
            .Where(t => t.TournamentId == tournamentId)
            .Select(t => (int?)t.Seed)
            .MaxAsync() ?? 0;
        db.TournamentTeams.Add(new TournamentTeam
        {
            TournamentId = tournamentId,
            TeamId = teamId,
            Seed = nextSeed + 1
        });
        await db.SaveChangesAsync();
        await ClearBracketAsync(tournamentId);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> RemoveTeamAsync(int tournamentId, int teamId)
    {
        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound");
        if (tournament.Status != TournamentStatus.Planned) return (false, "error.bracketLocked");

        var entry = await db.TournamentTeams
            .FirstOrDefaultAsync(t => t.TournamentId == tournamentId && t.TeamId == teamId);
        if (entry is null) return (true, null);

        db.TournamentTeams.Remove(entry);
        await db.SaveChangesAsync();
        await NormalizeSeedsAsync(tournamentId);
        await ClearBracketAsync(tournamentId);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> MoveTeamAsync(int tournamentId, int teamId, int direction)
    {
        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound");
        if (tournament.Status != TournamentStatus.Planned) return (false, "error.bracketLocked");

        var teams = await db.TournamentTeams
            .Where(t => t.TournamentId == tournamentId)
            .OrderBy(t => t.Seed)
            .ToListAsync();
        var index = teams.FindIndex(t => t.TeamId == teamId);
        if (index < 0) return (false, "error.teamNotFound");

        var swapIndex = index + direction;
        if (swapIndex < 0 || swapIndex >= teams.Count) return (true, null);

        (teams[index].Seed, teams[swapIndex].Seed) = (teams[swapIndex].Seed, teams[index].Seed);
        await db.SaveChangesAsync();
        await ClearBracketAsync(tournamentId);
        return (true, null);
    }

    public async Task NormalizeSeedsAsync(int tournamentId)
    {
        var teams = await db.TournamentTeams
            .Where(t => t.TournamentId == tournamentId)
            .OrderBy(t => t.Seed)
            .ToListAsync();
        for (var i = 0; i < teams.Count; i++) teams[i].Seed = i + 1;
        await db.SaveChangesAsync();
    }

    public async Task<(bool Ok, string? Error)> SetStatusAsync(int tournamentId, TournamentStatus status)
    {
        var tournament = await db.Tournaments
            .Include(t => t.Matches)
            .FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound");

        if (status == TournamentStatus.Ongoing && tournament.Status != TournamentStatus.Planned)
            return (false, "error.validation");
        if (status == TournamentStatus.Finished && tournament.Status != TournamentStatus.Ongoing)
            return (false, "error.validation");
        if (status == TournamentStatus.Ongoing && tournament.Matches.Count == 0)
            return (false, "error.bracketNotGenerated");

        tournament.Status = status;
        if (status == TournamentStatus.Finished) tournament.PredictionsOpen = false;
        tournament.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        logger.LogInformation("Tournament {TournamentId} status changed to {Status}", tournamentId, status);
        return (true, null);
    }

    public async Task<(bool Ok, string? Error)> SetPredictionsOpenAsync(int tournamentId, bool open)
    {
        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.Id == tournamentId);
        if (tournament is null) return (false, "error.tournamentNotFound");
        if (open)
        {
            if (tournament.Status == TournamentStatus.Finished)
                return (false, "tournament.predictionsClosed");
            if (!await db.Matches.AnyAsync(m => m.TournamentId == tournamentId))
                return (false, "admin.tournaments.generateFirst");
        }

        tournament.PredictionsOpen = open;
        tournament.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        logger.LogInformation("Predictions for tournament {TournamentId} set to {Open}", tournamentId, open);
        return (true, null);
    }

    public async Task SaveRoundPointsAsync(
        int tournamentId,
        IReadOnlyDictionary<(BracketSide Side, int Round), int> values)
    {
        foreach (var ((side, round), value) in values)
        {
            if (value < 0) throw new InvalidOperationException("validation.points");
            var setting = await db.TournamentRoundSettings
                .FirstOrDefaultAsync(r => r.TournamentId == tournamentId &&
                                          r.BracketSide == side && r.Round == round);
            if (setting is null)
            {
                db.TournamentRoundSettings.Add(new TournamentRoundSetting
                {
                    TournamentId = tournamentId,
                    BracketSide = side,
                    Round = round,
                    Points = value
                });
            }
            else
            {
                setting.Points = value;
            }
        }

        await db.SaveChangesAsync();
    }

    public async Task<(bool Ok, string? Error)> SaveMatchSettingsAsync(
        int matchId, DateTime? scheduledAt, int? pointsOverride)
    {
        var match = await db.Matches.FirstOrDefaultAsync(m => m.Id == matchId);
        if (match is null) return (false, "error.matchNotFound");
        if (pointsOverride is < 0) return (false, "validation.points");

        match.ScheduledAt = scheduledAt is null
            ? null
            : DateTime.SpecifyKind(scheduledAt.Value, DateTimeKind.Utc);
        match.PointsForCorrectPrediction = pointsOverride;
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<List<Team>> GetAvailableTeamsAsync(int tournamentId, string? search = null)
    {
        var selected = db.TournamentTeams.Where(t => t.TournamentId == tournamentId).Select(t => t.TeamId);
        var query = db.Teams.AsNoTracking().Where(t => !selected.Contains(t.Id));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || t.Tag.Contains(term));
        }

        return await query.OrderBy(t => t.Name).Take(50).ToListAsync();
    }
}
