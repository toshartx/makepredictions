using System.ComponentModel.DataAnnotations;

namespace MakePredictions.Web.Data;

public class AppUser
{
    public int Id { get; set; }

    [MaxLength(64)]
    public string Username { get; set; } = string.Empty;

    [MaxLength(64)]
    public string NormalizedUsername { get; set; } = string.Empty;

    [MaxLength(128)]
    public string? Email { get; set; }

    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; } = UserRole.Player;

    [MaxLength(64)]
    public string Nickname { get; set; } = string.Empty;

    public int PointsBalance { get; set; }

    [MaxLength(8)]
    public string PreferredLanguage { get; set; } = "ru";

    // Reserved for future game-account / OAuth login.
    [MaxLength(32)]
    public string? ExternalProvider { get; set; }

    [MaxLength(128)]
    public string? ExternalId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Prediction> Predictions { get; set; } = new List<Prediction>();
    public ICollection<PointTransaction> PointTransactions { get; set; } = new List<PointTransaction>();
    public ICollection<RewardRequest> RewardRequests { get; set; } = new List<RewardRequest>();
    public ICollection<StreamView> StreamViews { get; set; } = new List<StreamView>();
}

public class Team
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(4)]
    public string Tag { get; set; } = string.Empty;

    [MaxLength(512)]
    public string LogoUrl { get; set; } = string.Empty;

    public string Roster { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TournamentTeam> TournamentTeams { get; set; } = new List<TournamentTeam>();
}

public class Tournament
{
    public int Id { get; set; }

    [MaxLength(120)]
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public StageType StageType { get; set; } = StageType.SingleStage;

    public TournamentFormat Format { get; set; } = TournamentFormat.SingleElimination;

    public int TeamCount { get; set; }

    public TournamentStatus Status { get; set; } = TournamentStatus.Planned;

    public bool PredictionsOpen { get; set; }

    public int PointsForCorrectPrediction { get; set; } = 20;

    // Two-stage fields are modelled now, UI is intentionally postponed.
    public int? GroupCount { get; set; }
    public GroupFormat? GroupFormat { get; set; }
    public int? PlayoffTeamCount { get; set; }
    public TournamentFormat? PlayoffFormat { get; set; }

    public DateTime? BracketGeneratedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<TournamentTeam> TournamentTeams { get; set; } = new List<TournamentTeam>();
    public ICollection<Match> Matches { get; set; } = new List<Match>();
    public ICollection<TournamentRoundSetting> RoundSettings { get; set; } = new List<TournamentRoundSetting>();
    public ICollection<Stream> Streams { get; set; } = new List<Stream>();
}

public class TournamentTeam
{
    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;

    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;

    public int Seed { get; set; }
}

public class TournamentRoundSetting
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;
    public BracketSide BracketSide { get; set; }
    public int Round { get; set; }
    public int Points { get; set; }
}

public class Match
{
    public int Id { get; set; }

    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;

    public BracketSide BracketSide { get; set; } = BracketSide.Upper;

    public int Round { get; set; }

    public int MatchNumber { get; set; }

    public int? TeamAId { get; set; }
    public Team? TeamA { get; set; }

    public int? TeamBId { get; set; }
    public Team? TeamB { get; set; }

    public int? WinnerTeamId { get; set; }
    public Team? WinnerTeam { get; set; }

    public int? ScoreA { get; set; }
    public int? ScoreB { get; set; }

    public MatchStatus Status { get; set; } = MatchStatus.Pending;

    public DateTime? ScheduledAt { get; set; }

    public int? PointsForCorrectPrediction { get; set; }

    public int? NextMatchId { get; set; }
    public MatchSlot? NextMatchSlot { get; set; }

    public int? LoserNextMatchId { get; set; }
    public MatchSlot? LoserNextMatchSlot { get; set; }

    public DateTime? CompletedAt { get; set; }

    public ICollection<Prediction> Predictions { get; set; } = new List<Prediction>();
}

public class Prediction
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public int MatchId { get; set; }
    public Match Match { get; set; } = null!;

    public int PredictedWinnerTeamId { get; set; }
    public Team PredictedWinnerTeam { get; set; } = null!;

    public int? PredictedTeamAId { get; set; }
    public int? PredictedTeamBId { get; set; }

    public bool? IsCorrect { get; set; }

    public int BasePointsAwarded { get; set; }
    public int CorrectPointsAwarded { get; set; }

    public PredictionStatus Status { get; set; } = PredictionStatus.Active;

    public DateTime ConfirmedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class PointSetting
{
    [MaxLength(64)]
    public string Key { get; set; } = string.Empty;

    public int Value { get; set; }

    [MaxLength(256)]
    public string Description { get; set; } = string.Empty;
}

public class PointTransaction
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public int Amount { get; set; }

    public PointReason Reason { get; set; }

    [MaxLength(256)]
    public string Description { get; set; } = string.Empty;

    [MaxLength(32)]
    public string? ReferenceType { get; set; }

    public int? ReferenceId { get; set; }

    [MaxLength(128)]
    public string? IdempotencyKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Reward
{
    public int Id { get; set; }

    [MaxLength(120)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(512)]
    public string ImageUrl { get; set; } = string.Empty;

    public int Quantity { get; set; } = 1;

    public int RequiredPoints { get; set; }

    public int OrderIndex { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<RewardRequest> Requests { get; set; } = new List<RewardRequest>();
}

public class RewardRequest
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public int RewardId { get; set; }
    public Reward Reward { get; set; } = null!;

    public RewardRequestStatus Status { get; set; } = RewardRequestStatus.Requested;

    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? IssuedAt { get; set; }

    [MaxLength(256)]
    public string? AdminComment { get; set; }
}

public class Stream
{
    public int Id { get; set; }

    public int? TournamentId { get; set; }
    public Tournament? Tournament { get; set; }

    [MaxLength(160)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(512)]
    public string EmbedUrl { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public int? PointsForView { get; set; }

    // Side-panel interactions are a later iteration, but the schedule is configurable now.
    public int QuizCountMin { get; set; } = 3;
    public int QuizCountMax { get; set; } = 5;
    public int ButtonCountMin { get; set; } = 1;
    public int ButtonCountMax { get; set; } = 3;
    public int SessionHoursMin { get; set; } = 2;
    public int SessionHoursMax { get; set; } = 3;
    public int InteractionDurationSeconds { get; set; } = 60;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<StreamView> Views { get; set; } = new List<StreamView>();
}

public class StreamView
{
    public int Id { get; set; }

    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;

    public int StreamId { get; set; }
    public Stream Stream { get; set; } = null!;

    public int PointsAwarded { get; set; }

    public DateTime AwardedAt { get; set; } = DateTime.UtcNow;
}
