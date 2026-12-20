using System.Text.RegularExpressions;
using MakePredictions.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Services;

public sealed class TeamService(AppDbContext db)
{
    private static readonly Regex TagRegex = new("^[A-Za-z0-9]{2,4}$", RegexOptions.Compiled);

    public async Task<(IReadOnlyList<Team> Items, int Total)> GetPageAsync(
        int page, int pageSize = 8, string? search = null)
    {
        page = Math.Max(1, page);
        var query = db.Teams.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || t.Tag.Contains(term));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(t => t.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();
        return (items, total);
    }

    public async Task<List<Team>> GetAllAsync() =>
        await db.Teams.AsNoTracking().OrderBy(t => t.Name).ToListAsync();

    public async Task<Team?> GetAsync(int id) =>
        await db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);

    public async Task<Team?> GetPublicAsync(int id) =>
        await db.Teams
            .AsNoTracking()
            .Include(t => t.TournamentTeams).ThenInclude(tt => tt.Tournament)
            .FirstOrDefaultAsync(t => t.Id == id);

    public async Task<(bool Ok, string? Error, Team? Team)> SaveAsync(
        int? id,
        string name,
        string tag,
        string logoUrl,
        string roster,
        string description)
    {
        name = name.Trim();
        tag = tag.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(name)) return (false, "validation.required", null);
        if (!TagRegex.IsMatch(tag)) return (false, "validation.tag", null);

        var duplicate = id is int currentId
            ? await db.Teams.AnyAsync(t => t.Tag == tag && t.Id != currentId)
            : await db.Teams.AnyAsync(t => t.Tag == tag);
        if (duplicate) return (false, "validation.uniqueTag", null);

        Team? existing = null;
        if (id is int teamId)
        {
            existing = await db.Teams.FirstOrDefaultAsync(t => t.Id == teamId);
            if (existing is null) return (false, "error.teamNotFound", null);
        }

        var effectiveLogo = !string.IsNullOrWhiteSpace(logoUrl) ? logoUrl : existing?.LogoUrl;
        if (string.IsNullOrWhiteSpace(effectiveLogo)) return (false, "admin.teams.logoRequired", null);

        Team team;
        if (existing is not null)
        {
            team = existing;
        }
        else
        {
            team = new Team { CreatedAt = DateTime.UtcNow };
        }

        team.Name = name;
        team.Tag = tag;
        team.LogoUrl = effectiveLogo;
        team.Roster = roster.Trim();
        team.Description = description.Trim();

        if (existing is null) db.Teams.Add(team);

        await db.SaveChangesAsync();
        return (true, null, team);
    }

    public async Task<(bool Ok, string? Error)> DeleteAsync(int id)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == id);
        if (team is null) return (false, "error.teamNotFound");

        var used = await db.TournamentTeams.AnyAsync(t => t.TeamId == id) ||
                   await db.Matches.AnyAsync(m => m.TeamAId == id || m.TeamBId == id || m.WinnerTeamId == id) ||
                   await db.Predictions.AnyAsync(p => p.PredictedWinnerTeamId == id);
        if (used) return (false, "error.teamInUse");

        db.Teams.Remove(team);
        await db.SaveChangesAsync();
        return (true, null);
    }
}
