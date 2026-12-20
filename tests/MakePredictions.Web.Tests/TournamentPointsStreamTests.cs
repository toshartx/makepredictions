using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace MakePredictions.Web.Tests;

public class TournamentPointsStreamTests
{
    [Fact]
    public async Task Points_Settings_Award_Idempotency_And_History()
    {
        using var env = new TestDb();
        env.AddUser("player", balance: 5);
        var points = env.NewPoints();

        Assert.Equal(20, await points.GetSettingAsync("missing", 20));
        await points.SaveSettingsAsync(new Dictionary<string, int> { ["base_prediction"] = 25, ["stream_view"] = 10 });
        Assert.Equal(25, await points.GetSettingAsync("base_prediction", 0));
        Assert.Equal(2, (await points.GetAllSettingsAsync()).Count);
        await points.SaveSettingsAsync(new Dictionary<string, int> { ["base_prediction"] = 30 });
        Assert.Equal(30, await points.GetSettingAsync("base_prediction", 0));
        await Assert.ThrowsAsync<InvalidOperationException>(() => points.SaveSettingsAsync(new Dictionary<string, int> { ["x"] = -1 }));

        Assert.True(await points.TryAwardAsync(1, 10, PointReason.AdminAdjustment, "manual", "k1", "Ref", 5));
        Assert.False(await points.TryAwardAsync(1, 10, PointReason.AdminAdjustment, "manual", "k1"));
        Assert.False(await points.TryAwardAsync(1, 0, PointReason.AdminAdjustment, "zero"));
        await points.AwardAsync(1, 5, PointReason.AdminAdjustment, "second");
        await Assert.ThrowsAsync<InvalidOperationException>(() => points.TryAwardAsync(999, 1, PointReason.AdminAdjustment, "no user"));

        Assert.Equal(20, (await env.Db.Users.FindAsync(1))!.PointsBalance);
        var history = await points.GetHistoryAsync(1, 1, 1);
        Assert.Equal(2, history.Total);
        Assert.Single(history.Items);
        Assert.Equal(2, (await points.GetAllHistoryAsync(0, 10)).Total);
    }

    [Fact]
    public async Task Tournament_Crud_Seeding_Status_Points_And_Schedule()
    {
        using var env = new TestDb();
        var service = env.NewTournaments();
        var start = DateTime.UtcNow.AddDays(1);

        Assert.Equal("validation.required", (await service.SaveAsync(null, " ", "", start, start.AddDays(1), StageType.SingleStage, TournamentFormat.SingleElimination, 4, 20, null, null, null, null)).Error);
        Assert.Equal("validation.dateRange", (await service.SaveAsync(null, "T", "", start, start, StageType.SingleStage, TournamentFormat.SingleElimination, 4, 20, null, null, null, null)).Error);
        Assert.Equal("validation.teamCount", (await service.SaveAsync(null, "T", "", start, start.AddDays(1), StageType.SingleStage, TournamentFormat.SingleElimination, 1, 20, null, null, null, null)).Error);
        Assert.Equal("validation.points", (await service.SaveAsync(null, "T", "", start, start.AddDays(1), StageType.SingleStage, TournamentFormat.SingleElimination, 4, -1, null, null, null, null)).Error);

        var (ok, _, t) = await service.SaveAsync(null, "Cup", "Desc", start, start.AddDays(2), StageType.SingleStage, TournamentFormat.SingleElimination, 4, 20, null, null, null, null);
        Assert.True(ok);
        Assert.NotNull(await service.GetAsync(t!.Id));
        Assert.Single(await service.GetAllAsync());
        Assert.NotNull(await service.GetFullAsync(t.Id));
        Assert.Equal("error.tournamentNotFound", (await service.SaveAsync(999, "T", "", start, start.AddDays(1), StageType.SingleStage, TournamentFormat.SingleElimination, 4, 20, null, null, null, null)).Error);

        var teams = env.AddTeams(4);
        Assert.Equal("error.tournamentNotFound", (await service.AddTeamAsync(999, teams[0].Id)).Error);
        for (var i = 0; i < 4; i++) Assert.True((await service.AddTeamAsync(t.Id, teams[i].Id)).Ok);
        Assert.Equal("error.duplicate", (await service.AddTeamAsync(t.Id, teams[0].Id)).Error);

        var seedBefore = (await env.Db.TournamentTeams.Where(x => x.TournamentId == t.Id).OrderBy(x => x.Seed).ToListAsync());
        Assert.True((await service.MoveTeamAsync(t.Id, seedBefore[0].TeamId, 1)).Ok);
        Assert.True((await service.MoveTeamAsync(t.Id, seedBefore[0].TeamId, -1)).Ok);
        Assert.True((await service.MoveTeamAsync(t.Id, seedBefore[0].TeamId, -1)).Ok);
        Assert.Equal("error.teamNotFound", (await service.MoveTeamAsync(t.Id, 999, 1)).Error);
        Assert.Empty(await service.GetAvailableTeamsAsync(t.Id));
        env.AddTeam("Unused", "UN");
        Assert.Contains(await service.GetAvailableTeamsAsync(t.Id, "Unu"), x => x.Tag == "UN");

        Assert.Equal("error.bracketNotGenerated", (await service.SetStatusAsync(t.Id, TournamentStatus.Ongoing)).Error);
        Assert.Equal("error.validation", (await service.SetStatusAsync(t.Id, TournamentStatus.Finished)).Error);
        Assert.Equal("error.tournamentNotFound", (await service.SetStatusAsync(999, TournamentStatus.Ongoing)).Error);

        Assert.Equal("error.matchNotFound", (await service.SaveMatchSettingsAsync(999, null, 5)).Error);
        Assert.Equal("error.matchNotFound", (await service.SaveMatchSettingsAsync(999, null, null)).Error);
        await service.SaveRoundPointsAsync(t.Id, new Dictionary<(BracketSide, int), int> { [(BracketSide.Upper, 1)] = 10 });
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveRoundPointsAsync(t.Id, new Dictionary<(BracketSide, int), int> { [(BracketSide.Upper, 1)] = -1 }));
        await service.SaveRoundPointsAsync(t.Id, new Dictionary<(BracketSide, int), int> { [(BracketSide.Upper, 1)] = 15 });
        Assert.Equal(15, (await env.Db.TournamentRoundSettings.FirstAsync()).Points);

        var match = new Match { TournamentId = t.Id, BracketSide = BracketSide.Upper, Round = 1, MatchNumber = 1 };
        env.Db.Matches.Add(match);
        env.Db.SaveChanges();
        Assert.True((await service.SaveMatchSettingsAsync(match.Id, start, 7)).Ok);
        Assert.Equal("validation.points", (await service.SaveMatchSettingsAsync(match.Id, start, -2)).Error);

        Assert.True((await service.SetPredictionsOpenAsync(t.Id, true)).Ok);
        Assert.True((await service.SetPredictionsOpenAsync(t.Id, false)).Ok);
        Assert.Equal("error.tournamentNotFound", (await service.SetPredictionsOpenAsync(999, false)).Error);

        Assert.True((await service.SetStatusAsync(t.Id, TournamentStatus.Ongoing)).Ok);
        Assert.Equal("error.validation", (await service.SetStatusAsync(t.Id, TournamentStatus.Ongoing)).Error);
        Assert.True((await service.SetStatusAsync(t.Id, TournamentStatus.Finished)).Ok);
        Assert.False((await env.Db.Tournaments.FindAsync(t.Id))!.PredictionsOpen);
        Assert.Equal("tournament.predictionsClosed", (await service.SetPredictionsOpenAsync(t.Id, true)).Error);

        env.Db.Matches.Remove(match);
        env.Db.SaveChanges();
        Assert.Equal("error.bracketLocked", (await service.RemoveTeamAsync(t.Id, teams[0].Id)).Error);

        var planned = env.AddTournament();
        env.SeedTeams(planned, 4);
        var plannedTeamId = (await env.Db.TournamentTeams.FirstAsync(x => x.TournamentId == planned.Id)).TeamId;
        Assert.True((await service.RemoveTeamAsync(planned.Id, plannedTeamId)).Ok);
        Assert.True((await service.RemoveTeamAsync(planned.Id, 999)).Ok);
        await service.NormalizeSeedsAsync(planned.Id);
        for (var i = 0; i < 3; i++)
        {
            var tt = await env.Db.TournamentTeams.FirstAsync(x => x.TournamentId == planned.Id);
            env.Db.TournamentTeams.Remove(tt);
        }
        env.Db.SaveChanges();
        var (delOk, delErr) = await service.DeleteAsync(planned.Id);
        Assert.Null(delErr);
        Assert.True(delOk);
        var missingDelete = await service.DeleteAsync(999);
        Assert.False(missingDelete.Ok);
        Assert.Equal("error.tournamentNotFound", missingDelete.Error);

        var toClear = env.AddTournament();
        env.SeedTeams(toClear, 2);
        env.Db.Matches.Add(new Match { TournamentId = toClear.Id, BracketSide = BracketSide.Upper, Round = 1, MatchNumber = 1 });
        env.Db.SaveChanges();
        await service.ClearBracketAsync(toClear.Id);
        Assert.Empty(await env.Db.Matches.Where(m => m.TournamentId == toClear.Id).ToListAsync());
    }

    [Fact]
    public async Task Stream_Crud_Views_Are_Idempotent()
    {
        using var env = new TestDb();
        env.AddUser("player", balance: 0);
        var service = env.NewStreams();
        var tournament = env.AddTournament();

        Assert.Equal("validation.required", (await service.SaveAsync(null, " ", "https://e.test/1", null, true, null, 3, 5, 1, 3, 2, 3, 60)).Error);
        Assert.Equal("validation.embedUrl", (await service.SaveAsync(null, "S", "http://e.test/1", null, true, null, 3, 5, 1, 3, 2, 3, 60)).Error);
        Assert.Equal("validation.points", (await service.SaveAsync(null, "S", "https://e.test/1", null, true, -1, 3, 5, 1, 3, 2, 3, 60)).Error);
        Assert.Equal("error.validation", (await service.SaveAsync(null, "S", "https://e.test/1", null, true, 1, 5, 3, 1, 3, 2, 3, 60)).Error);
        Assert.Equal("error.streamNotFound", (await service.SaveAsync(999, "S", "https://e.test/1", null, true, null, 3, 5, 1, 3, 2, 3, 60)).Error);

        var (ok, _, stream) = await service.SaveAsync(null, " Stream ", "https://e.test/1", tournament.Id, true, 12, 3, 5, 1, 3, 2, 3, 60);
        Assert.True(ok);
        Assert.Equal("Stream", stream!.Title);
        Assert.NotNull(await service.GetAsync(stream.Id));
        Assert.Single(await service.GetAllAsync());
        Assert.Single(await service.GetActiveAsync());
        Assert.NotNull(await service.GetActiveForTournamentAsync(tournament.Id));
        Assert.Single(await service.GetForTournamentAsync(tournament.Id));
        Assert.True((await service.SaveAsync(stream.Id, "Updated", "https://e.test/2", null, false, null, 3, 5, 1, 3, 2, 3, 60)).Ok);

        var first = await service.AwardViewAsync(1, stream.Id);
        Assert.Equal((0, false), first); // inactive stream

        Assert.True((await service.SaveAsync(stream.Id, "Updated", "https://e.test/2", tournament.Id, true, null, 3, 5, 1, 3, 2, 3, 60)).Ok);
        await env.NewPoints().SaveSettingsAsync(new Dictionary<string, int> { [PointKeys.StreamView] = 10 });
        var awarded = await service.AwardViewAsync(1, stream.Id);
        Assert.Equal(10, awarded.Awarded);
        Assert.False(awarded.AlreadyAwarded);
        var second = await service.AwardViewAsync(1, stream.Id);
        Assert.Equal(0, second.Awarded);
        Assert.True(second.AlreadyAwarded);
        Assert.Equal((0, false), await service.AwardViewAsync(999, 999));

        var zero = await service.SaveAsync(null, "Zero", "https://e.test/z", tournament.Id, true, 0, 3, 5, 1, 3, 2, 3, 60);
        Assert.Equal(0, (await service.AwardViewAsync(1, zero.Stream!.Id)).Awarded);

        Assert.Equal("error.streamNotFound", (await service.DeleteAsync(999)).Error);
        Assert.True((await service.DeleteAsync(zero.Stream.Id)).Ok);
    }
}
