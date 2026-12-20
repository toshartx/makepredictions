using MakePredictions.Web.Data;

namespace MakePredictions.Web.Services;



public sealed class ProjectedMatch
{
    public required Match Match { get; init; }
    public int? TeamAId { get; set; }
    public int? TeamBId { get; set; }
    public bool TeamAActual { get; set; }
    public bool TeamBActual { get; set; }
    public bool BothKnown => TeamAId is not null && TeamBId is not null;
}

public sealed class BracketProjectionService
{
    public IReadOnlyDictionary<int, ProjectedMatch> Project(
        IEnumerable<Match> sourceMatches,
        IReadOnlyDictionary<int, int> picks)
    {
        var matches = sourceMatches
            .OrderBy(m => m.BracketSide switch
            {
                BracketSide.Upper => 0,
                BracketSide.Lower => 1,
                _ => 2
            })
            .ThenBy(m => m.Round)
            .ThenBy(m => m.MatchNumber)
            .ToList();

        var winnerSources = new Dictionary<(int Target, MatchSlot Slot), Match>();
        var loserSources = new Dictionary<(int Target, MatchSlot Slot), Match>();
        foreach (var m in matches)
        {
            if (m.NextMatchId is int nextId && m.NextMatchSlot is MatchSlot nextSlot)
                winnerSources[(nextId, nextSlot)] = m;
            if (m.LoserNextMatchId is int loserId && m.LoserNextMatchSlot is MatchSlot loserSlot)
                loserSources[(loserId, loserSlot)] = m;
        }

        var result = new Dictionary<int, ProjectedMatch>();
        foreach (var match in matches)
        {
            var projected = new ProjectedMatch
            {
                Match = match,
                TeamAId = match.TeamAId,
                TeamBId = match.TeamBId,
                TeamAActual = match.TeamAId is not null,
                TeamBActual = match.TeamBId is not null
            };

            if (projected.TeamAId is null)
                projected.TeamAId = ResolveSlot(match, MatchSlot.A, winnerSources, loserSources, result, picks);
            if (projected.TeamBId is null)
                projected.TeamBId = ResolveSlot(match, MatchSlot.B, winnerSources, loserSources, result, picks);

            result[match.Id] = projected;
        }

        return result;
    }

    private static int? ResolveSlot(
        Match target,
        MatchSlot slot,
        Dictionary<(int Target, MatchSlot Slot), Match> winnerSources,
        Dictionary<(int Target, MatchSlot Slot), Match> loserSources,
        Dictionary<int, ProjectedMatch> projected,
        IReadOnlyDictionary<int, int> picks)
    {
        Match? source = null;
        var useLoser = false;

        if (winnerSources.TryGetValue((target.Id, slot), out var winnerSource))
        {
            source = winnerSource;
        }
        else if (loserSources.TryGetValue((target.Id, slot), out var loserSource))
        {
            source = loserSource;
            useLoser = true;
        }

        if (source is null) return null;
        if (!projected.TryGetValue(source.Id, out var sourceProjection))
            return null;

        if (source.Status == MatchStatus.Cancelled)
            return null;

        if (source.Status == MatchStatus.Completed)
        {
            if (source.WinnerTeamId is not int winnerId) return null;
            if (!useLoser) return winnerId;

            if (source.TeamAId == winnerId) return source.TeamBId;
            if (source.TeamBId == winnerId) return source.TeamAId;
            return null;
        }

        if (!picks.TryGetValue(source.Id, out var pick)) return null;
        if (pick != sourceProjection.TeamAId && pick != sourceProjection.TeamBId) return null;

        if (!useLoser) return pick;
        return sourceProjection.TeamAId == pick ? sourceProjection.TeamBId : sourceProjection.TeamAId;
    }
}
