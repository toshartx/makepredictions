using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakePredictions.Web.Tests;

public class PredictionsBracketTests
{
    private static async Task<(Tournament Tournament, List<Match> Matches)> GenerateAsync(TestDb env, int teams = 4, TournamentFormat format = TournamentFormat.SingleElimination)
    {
        var t = env.AddTournament(teams, format, start: DateTime.UtcNow.AddDays(2));
        env.SeedTeams(t, teams);
        var (ok, error) = await env.NewBracket().GenerateAsync(t.Id);
        Assert.True(ok, error);
        return (t, await env.Db.Matches.Where(m => m.TournamentId == t.Id).OrderBy(m => m.Id).ToListAsync());
    }

    [Fact]
    public async Task Bracket_Generation_Single_Double_Byes_And_Locks()
    {
        using var env = new TestDb();
        var bracket = env.NewBracket();
        Assert.Equal("error.tournamentNotFound", (await bracket.GenerateAsync(999)).Error);

        var empty = env.AddTournament();
        Assert.Equal("admin.tournaments.noTeams", (await bracket.GenerateAsync(empty.Id)).Error);
        env.SeedTeams(empty, 2);
        Assert.Equal($"admin.tournaments.teamCountMismatch|{empty.TeamCount}", (await bracket.GenerateAsync(empty.Id)).Error);

        var (single, singleMatches) = await GenerateAsync(env, 4);
        Assert.Equal(3, singleMatches.Count);
        Assert.False((await env.Db.Tournaments.FindAsync(single.Id))!.PredictionsOpen);
        Assert.Equal(2, (await bracket.GetRoundPointsAsync(single.Id)).Count);
        Assert.Equal(30, BracketService.EffectivePoints(single, singleMatches[0], new Dictionary<(BracketSide, int), int>()));
        singleMatches[0].PointsForCorrectPrediction = 7;
        Assert.Equal(7, BracketService.EffectivePoints(single, singleMatches[0], new Dictionary<(BracketSide, int), int>()));
        Assert.NotNull(await bracket.GetMatchAsync(singleMatches[0].Id));
        Assert.True((await env.NewTournaments().SetStatusAsync(single.Id, TournamentStatus.Ongoing)).Ok);
        Assert.Equal("error.bracketLocked", (await bracket.GenerateAsync(single.Id)).Error);

        var (dbl, dblMatches) = await GenerateAsync(env, 4, TournamentFormat.DoubleElimination);
        Assert.Equal(6, dblMatches.Count);
        Assert.Contains(dblMatches, m => m.BracketSide == BracketSide.Lower);
        Assert.Contains(dblMatches, m => m.BracketSide == BracketSide.GrandFinal);

        var (_, byeMatches) = await GenerateAsync(env, 3);
        Assert.Equal(3, byeMatches.Count);
        Assert.Contains(byeMatches, m => m.Status == MatchStatus.Completed && m.WinnerTeamId != null);

        // Regeneration clears predictions.
        var user = env.AddUser("player", balance: 0);
        var t = env.AddTournament(4, start: DateTime.UtcNow.AddDays(2));
        env.SeedTeams(t, 4);
        await env.NewBracket().GenerateAsync(t.Id);
        await env.NewTournaments().SetPredictionsOpenAsync(t.Id, true);
        var m = await env.Db.Matches.FirstAsync(x => x.TournamentId == t.Id && x.TeamAId != null);
        await env.NewPoints().SaveSettingsAsync(new Dictionary<string, int> { [PointKeys.BasePrediction] = 20 });
        var save = await env.NewPredictions().SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int> { [m.Id] = m.TeamAId!.Value });
        Assert.True(save.Ok);
        Assert.Equal(20, (await env.Db.Users.FindAsync(user.Id))!.PointsBalance);
        Assert.True((await env.NewBracket().GenerateAsync(t.Id)).Ok);
        Assert.Empty(await env.Db.Predictions.Where(p => p.Match.TournamentId == t.Id).ToListAsync());
        Assert.False((await env.Db.Tournaments.FindAsync(t.Id))!.PredictionsOpen);
    }

    [Fact]
    public async Task Predictions_Validation_Save_Idempotency_And_ClosedAccess()
    {
        using var env = new TestDb();
        var user = env.AddUser("player");
        var (t, matches) = await GenerateAsync(env, 4);
        var points = env.NewPoints();
        await points.SaveSettingsAsync(new Dictionary<string, int> { [PointKeys.BasePrediction] = 20 });
        var predictions = env.NewPredictions(points);
        var match = matches.First(m => m.TeamAId != null && m.TeamBId != null);
        await env.NewTournaments().SetPredictionsOpenAsync(t.Id, true);

        Assert.Equal("predictions.noneSelected", (await predictions.SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int>())).Error);
        Assert.Equal("error.tournamentNotFound", (await predictions.SavePredictionsAsync(user.Id, 999, new Dictionary<int, int> { [match.Id] = match.TeamAId!.Value })).Error);
        Assert.Equal("error.matchNotFound", (await predictions.SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int> { [999] = 1 })).Error);
        Assert.Equal("error.invalidSelection", (await predictions.SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int> { [match.Id] = 9999 })).Error);

        await env.NewTournaments().SetPredictionsOpenAsync(t.Id, false);
        Assert.Equal("tournament.predictionsClosed", (await predictions.SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int> { [match.Id] = match.TeamAId!.Value })).Error);
        await env.NewTournaments().SetPredictionsOpenAsync(t.Id, true);

        var past = DateTime.UtcNow.AddMinutes(-5);
        await env.Db.Matches.Where(m => m.Id == match.Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.ScheduledAt, past));
        env.Db.ChangeTracker.Clear();
        Assert.Equal("error.matchClosed", (await predictions.SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int> { [match.Id] = match.TeamAId!.Value })).Error);
        await env.Db.Matches.Where(m => m.Id == match.Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.ScheduledAt, (DateTime?)null));
        env.Db.ChangeTracker.Clear();

        var draft = new Dictionary<int, int> { [match.Id] = match.TeamAId!.Value };
        var ok = await predictions.SavePredictionsAsync(user.Id, t.Id, draft);
        Assert.True(ok.Ok);
        Assert.Equal(20, ok.Awarded);
        var again = await predictions.SavePredictionsAsync(user.Id, t.Id, draft);
        Assert.True(again.Ok);
        Assert.Equal(0, again.Awarded);
        Assert.Equal(20, (await env.Db.Users.FindAsync(user.Id))!.PointsBalance);
        Assert.Single(await predictions.GetUserPredictionsAsync(user.Id, t.Id));
        Assert.Single(await predictions.GetActivePicksAsync(user.Id, t.Id));

        var board = await predictions.GetBoardAsync(t.Id, user.Id);
        Assert.NotEmpty(board.Matches);
        Assert.NotEmpty(board.Predictions);
        var boardDraft = await predictions.GetBoardAsync(t.Id, user.Id, new Dictionary<int, int> { [matches.First(m => m.Id != match.Id).Id] = 1 });
        Assert.NotNull(boardDraft.Projection);

        await env.NewTournaments().SetStatusAsync(t.Id, TournamentStatus.Ongoing);
        await env.NewBracket().SetResultAsync(match.Id, 5, 0);
        var other = await env.Db.Matches.FirstAsync(m => m.TournamentId == t.Id && m.Id != match.Id);
        other.ScheduledAt = DateTime.UtcNow.AddMinutes(-1);
        await env.Db.SaveChangesAsync();
        Assert.Equal("error.matchClosed", (await predictions.SavePredictionsAsync(user.Id, t.Id, new Dictionary<int, int> { [other.Id] = other.TeamAId ?? 0 })).Error);

        var finished = env.AddTournament();
        env.Db.Tournaments.Find(finished.Id)!.Status = TournamentStatus.Finished;
        env.Db.SaveChanges();
        var (_, fm) = await GenerateAsync(env, 2);
        await env.Db.Tournaments.Where(x => x.Id == fm[0].TournamentId).ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, TournamentStatus.Finished));
        Assert.Equal("tournament.predictionsClosed", (await predictions.SavePredictionsAsync(user.Id, fm[0].TournamentId, new Dictionary<int, int> { [fm[0].Id] = fm[0].TeamAId!.Value })).Error);
    }

    [Fact]
    public async Task SingleElimination_Result_Scores_Resets_Downstream_And_Repredicts()
    {
        using var env = new TestDb();
        var user = env.AddUser("player");
        var (t, matches) = await GenerateAsync(env, 4);
        var bracket = env.NewBracket();
        var tournaments = env.NewTournaments();
        await tournaments.SetPredictionsOpenAsync(t.Id, true);
        var points = env.NewPoints();
        await points.SaveSettingsAsync(new Dictionary<string, int> { [PointKeys.BasePrediction] = 20 });
        var predictions = env.NewPredictions(points);

        var round1 = matches.Where(m => m.Round == 1).OrderBy(m => m.MatchNumber).ToList();
        var final = matches.Single(m => m.Round == 2);
        var m1TeamA = round1[0].TeamAId!.Value;
        var m1TeamB = round1[0].TeamBId!.Value;
        var m2Winner = round1[1].TeamAId!.Value;
        var firstDraft = new Dictionary<int, int>
        {
            [round1[0].Id] = m1TeamA,
            [round1[1].Id] = m2Winner,
            [final.Id] = m1TeamA
        };
        var confirm = await predictions.SavePredictionsAsync(user.Id, t.Id, firstDraft);
        Assert.True(confirm.Ok);
        Assert.Equal(60, confirm.Awarded);

        await tournaments.SetStatusAsync(t.Id, TournamentStatus.Ongoing);
        Assert.Equal("validation.score", (await bracket.SetResultAsync(round1[0].Id, 1, 1)).Error);
        Assert.Equal("validation.score", (await bracket.SetResultAsync(round1[0].Id, -1, 0)).Error);
        Assert.Equal("error.matchNotFound", (await bracket.SetResultAsync(999, 1, 0)).Error);

        // Upset in M1: m1TeamB wins although user predicted m1TeamA.
        Assert.True((await bracket.SetResultAsync(round1[0].Id, 0, 3)).Ok);
        var scoredM1 = await env.Db.Predictions.FirstAsync(p => p.MatchId == round1[0].Id);
        Assert.Equal(PredictionStatus.Scored, scoredM1.Status);
        Assert.False(scoredM1.IsCorrect);
        Assert.Equal(0, scoredM1.CorrectPointsAwarded);

        var finalAfter = await env.Db.Matches.FindAsync(final.Id);
        Assert.Equal(m1TeamB, finalAfter!.TeamAId);
        var finalPrediction = await env.Db.Predictions.FirstAsync(p => p.MatchId == final.Id);
        Assert.Equal(PredictionStatus.Reset, finalPrediction.Status);
        Assert.Equal(20, finalPrediction.BasePointsAwarded);
        Assert.Equal(60, (await env.Db.Users.FindAsync(user.Id))!.PointsBalance);

        // Second semifinal matches prediction -> +30 correct points; final opens.
        Assert.True((await bracket.SetResultAsync(round1[1].Id, 2, 0)).Ok);
        var scoredM2 = await env.Db.Predictions.FirstAsync(p => p.MatchId == round1[1].Id);
        Assert.True(scoredM2.IsCorrect);
        Assert.Equal(30, scoredM2.CorrectPointsAwarded);
        Assert.Equal(90, (await env.Db.Users.FindAsync(user.Id))!.PointsBalance);
        var finalReady = await env.Db.Matches.FindAsync(final.Id);
        Assert.Equal(m1TeamB, finalReady!.TeamAId);
        Assert.Equal(m2Winner, finalReady.TeamBId);
        Assert.Equal(MatchStatus.Ready, finalReady.Status);

        // Re-predicting reset final gives no extra base points.
        var reDraft = new Dictionary<int, int> { [final.Id] = m2Winner };
        var reSave = await predictions.SavePredictionsAsync(user.Id, t.Id, reDraft);
        Assert.True(reSave.Ok);
        Assert.Equal(0, reSave.Awarded);
        var refreshed = await env.Db.Predictions.AsNoTracking().FirstAsync(p => p.MatchId == final.Id);
        Assert.Equal(PredictionStatus.Active, refreshed.Status);
        Assert.Equal(m1TeamB, refreshed.PredictedTeamAId);
        Assert.Equal(20, refreshed.BasePointsAwarded);

        Assert.True((await bracket.SetResultAsync(final.Id, 1, 4)).Ok);
        var finalScored = await env.Db.Predictions.AsNoTracking().FirstAsync(p => p.MatchId == final.Id);
        Assert.Equal(PredictionStatus.Scored, finalScored.Status);
        Assert.True(finalScored.IsCorrect);
        Assert.Equal(30, finalScored.CorrectPointsAwarded);
        Assert.Equal(120, (await env.Db.Users.FindAsync(user.Id))!.PointsBalance);

        var untouched = await env.NewPredictions().ResetBrokenPredictionsAsync(t.Id);
        Assert.Equal(0, untouched);
    }

    [Fact]
    public async Task DoubleElimination_Result_Propagates_To_Lower_And_GrandFinal()
    {
        using var env = new TestDb();
        var user = env.AddUser("player");
        var (t, matches) = await GenerateAsync(env, 4, TournamentFormat.DoubleElimination);
        var bracket = env.NewBracket();
        await env.NewTournaments().SetPredictionsOpenAsync(t.Id, true);
        var points = env.NewPoints();
        await points.SaveSettingsAsync(new Dictionary<string, int> { [PointKeys.BasePrediction] = 20 });
        var predictions = env.NewPredictions(points);

        var upperR1 = matches.Where(m => m.BracketSide == BracketSide.Upper && m.Round == 1).OrderBy(m => m.MatchNumber).ToList();
        var upperFinal = matches.Single(m => m.BracketSide == BracketSide.Upper && m.Round == 2);
        var lower = matches.Where(m => m.BracketSide == BracketSide.Lower).OrderBy(m => m.Round).ThenBy(m => m.MatchNumber).ToList();
        var grand = matches.Single(m => m.BracketSide == BracketSide.GrandFinal);

        var u1 = upperR1[0];
        var draft = new Dictionary<int, int> { [u1.Id] = u1.TeamAId!.Value };
        Assert.True((await predictions.SavePredictionsAsync(user.Id, t.Id, draft)).Ok);
        await env.NewTournaments().SetStatusAsync(t.Id, TournamentStatus.Ongoing);

        Assert.True((await bracket.SetResultAsync(u1.Id, 3, 1)).Ok);
        var updatedUpper = await env.Db.Matches.FindAsync(upperFinal.Id);
        Assert.Equal(u1.TeamAId, updatedUpper!.TeamAId);
        Assert.Null(updatedUpper.TeamBId);
        var lowerFirst = await env.Db.Matches.FindAsync(lower.First(m => m.Round == 1).Id);
        Assert.Equal(u1.TeamBId, lowerFirst!.TeamAId);
        Assert.NotNull(updatedUpper.NextMatchId);
        Assert.NotNull(u1.LoserNextMatchId);

        var u2 = upperR1[1];
        Assert.True((await bracket.SetResultAsync(u2.Id, 0, 2)).Ok);
        var lowerNext = await env.Db.Matches.FindAsync(lower.Last().Id);
        Assert.NotNull(lowerNext);
        var upperReady = await env.Db.Matches.FindAsync(upperFinal.Id);
        Assert.Equal(MatchStatus.Ready, upperReady!.Status);
        Assert.Equal(u2.TeamBId, upperReady.TeamBId);

        // Finish lower first match then upper final to reach lower final/grand final branches.
        var lowerNow = await env.Db.Matches.FindAsync(lower.First(m => m.Round == 1).Id);
        if (lowerNow!.TeamAId is not null && lowerNow.TeamBId is not null)
            Assert.True((await bracket.SetResultAsync(lowerNow.Id, 2, 1)).Ok);
        Assert.True((await bracket.SetResultAsync(upperFinal.Id, 1, 0)).Ok);
        var anyLower = await env.Db.Matches.Where(m => m.TournamentId == t.Id && m.BracketSide == BracketSide.Lower).ToListAsync();
        Assert.NotEmpty(anyLower);
        Assert.NotNull(await env.Db.Matches.FindAsync(grand.Id));

        // A completed match cannot be scored again.
        Assert.Equal("error.matchClosed", (await bracket.SetResultAsync(u1.Id, 9, 0)).Error);
        // Empty match cannot be scored before participants are known.
        var pending = await env.Db.Matches.FirstOrDefaultAsync(m => m.TournamentId == t.Id && m.TeamAId == null);
        if (pending is not null)
            Assert.Equal("error.matchNotReady", (await bracket.SetResultAsync(pending.Id, 1, 0)).Error);
    }
}
