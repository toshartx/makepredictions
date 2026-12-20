using System.Security.Claims;
using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace MakePredictions.Web.Tests;

public sealed class FakeAuthStateProvider : AuthenticationStateProvider
{
    public ClaimsPrincipal User { get; set; } = new(new ClaimsIdentity());
    public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
        Task.FromResult(new AuthenticationState(User));
}

public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public AppDbContext Db { get; }
    public string UploadsDir { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        Db = new AppDbContext(options);
        Db.Database.EnsureCreated();
        UploadsDir = Path.Combine(Path.GetTempPath(), "mp-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(UploadsDir);
    }

    public UserState NewUserState()
    {
        return new UserState(Db, new FakeAuthStateProvider(), new HttpContextAccessor());
    }

    public PointsService NewPoints() => new(Db, NewUserState(), NullLogger<PointsService>.Instance);

    public PredictionService NewPredictions(PointsService? points = null)
        => new(Db, new BracketProjectionService(), points ?? NewPoints(), NullLogger<PredictionService>.Instance);

    public BracketService NewBracket(PointsService? points = null, PredictionService? predictions = null)
        => new(Db, points ?? NewPoints(), predictions ?? NewPredictions(), NullLogger<BracketService>.Instance);

    public StreamService NewStreams() => new(Db, NewPoints(), NullLogger<StreamService>.Instance);

    public RewardService NewRewards() => new(Db, NullLogger<RewardService>.Instance);

    public AdminService NewAdmin() => new(Db, NullLogger<AdminService>.Instance);

    public TournamentService NewTournaments() => new(Db, NullLogger<TournamentService>.Instance);

    public TeamService NewTeams() => new(Db);

    public AuthService NewAuth() => new(Db, new Microsoft.AspNetCore.Identity.PasswordHasher<AppUser>(), new DevExternalAuthProvider());

    public AppUser AddUser(string username = "player", int balance = 0, UserRole role = UserRole.Player, string? password = "player123")
    {
        var user = new AppUser
        {
            Username = username,
            NormalizedUsername = AuthService.NormalizeUsername(username),
            Nickname = username + " nick",
            Role = role,
            PointsBalance = balance,
            PreferredLanguage = "ru"
        };
        if (password is not null)
            user.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<AppUser>().HashPassword(user, password);
        Db.Users.Add(user);
        Db.SaveChanges();
        return user;
    }

    private int _teamSeq;

    public Team AddTeam(string name = "Team", string? tag = null)
    {
        var seq = ++_teamSeq;
        tag ??= $"T{seq}";
        var team = new Team { Name = name, Tag = tag, LogoUrl = "/images/teams/brs.svg" };
        Db.Teams.Add(team);
        Db.SaveChanges();
        return team;
    }

    public Tournament AddTournament(int teamCount = 4, TournamentFormat format = TournamentFormat.SingleElimination, DateTime? start = null)
    {
        var tournament = new Tournament
        {
            Title = "Test Cup",
            Description = "Desc",
            StartDate = start ?? DateTime.UtcNow.AddDays(2),
            EndDate = (start ?? DateTime.UtcNow.AddDays(2)).AddDays(5),
            TeamCount = teamCount,
            Format = format,
            PointsForCorrectPrediction = 30,
            PredictionsOpen = true
        };
        Db.Tournaments.Add(tournament);
        Db.SaveChanges();
        return tournament;
    }

    public List<Team> AddTeams(int count)
    {
        var teams = new List<Team>();
        for (var i = 0; i < count; i++)
            teams.Add(AddTeam($"Team {i + 1}"));
        return teams;
    }

    public List<TournamentTeam> SeedTeams(Tournament tournament, int count)
    {
        var teams = AddTeams(count);
        var list = new List<TournamentTeam>();
        for (var i = 0; i < teams.Count; i++)
        {
            var tt = new TournamentTeam { TournamentId = tournament.Id, TeamId = teams[i].Id, Seed = i + 1 };
            Db.TournamentTeams.Add(tt);
            list.Add(tt);
        }
        Db.SaveChanges();
        return list;
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
        try { Directory.Delete(UploadsDir, recursive: true); } catch { }
    }
}
