using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<TournamentTeam> TournamentTeams => Set<TournamentTeam>();
    public DbSet<TournamentRoundSetting> TournamentRoundSettings => Set<TournamentRoundSetting>();
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<Prediction> Predictions => Set<Prediction>();
    public DbSet<PointSetting> PointSettings => Set<PointSetting>();
    public DbSet<PointTransaction> PointTransactions => Set<PointTransaction>();
    public DbSet<Reward> Rewards => Set<Reward>();
    public DbSet<RewardRequest> RewardRequests => Set<RewardRequest>();
    public DbSet<Stream> Streams => Set<Stream>();
    public DbSet<StreamView> StreamViews => Set<StreamView>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.NormalizedUsername).IsUnique();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.PointsBalance).HasDefaultValue(0);
        });

        b.Entity<Team>(e =>
        {
            e.HasIndex(x => x.Tag).IsUnique();
            e.HasIndex(x => x.Name);
        });

        b.Entity<Tournament>(e =>
        {
            e.Property(x => x.StageType).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Format).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.GroupFormat).HasConversion<string>().HasMaxLength(24);
            e.Property(x => x.PlayoffFormat).HasConversion<string>().HasMaxLength(24);
            e.HasIndex(x => new { x.Status, x.StartDate });
        });

        b.Entity<TournamentTeam>(e =>
        {
            e.HasKey(x => new { x.TournamentId, x.TeamId });
            e.HasOne(x => x.Tournament).WithMany(x => x.TournamentTeams)
                .HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Team).WithMany(x => x.TournamentTeams)
                .HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TournamentId, x.Seed });
        });

        b.Entity<TournamentRoundSetting>(e =>
        {
            e.Property(x => x.BracketSide).HasConversion<string>().HasMaxLength(16);
            e.HasOne(x => x.Tournament).WithMany(x => x.RoundSettings)
                .HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.TournamentId, x.BracketSide, x.Round }).IsUnique();
        });

        b.Entity<Match>(e =>
        {
            e.Property(x => x.BracketSide).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.NextMatchSlot).HasConversion<string>().HasMaxLength(4);
            e.Property(x => x.LoserNextMatchSlot).HasConversion<string>().HasMaxLength(4);
            e.HasOne(x => x.Tournament).WithMany(x => x.Matches)
                .HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.TeamA).WithMany().HasForeignKey(x => x.TeamAId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TeamB).WithMany().HasForeignKey(x => x.TeamBId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WinnerTeam).WithMany().HasForeignKey(x => x.WinnerTeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Match>().WithMany().HasForeignKey(x => x.NextMatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Match>().WithMany().HasForeignKey(x => x.LoserNextMatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TournamentId, x.BracketSide, x.Round, x.MatchNumber }).IsUnique();
            e.HasIndex(x => x.TournamentId);
            e.HasIndex(x => x.TeamAId);
            e.HasIndex(x => x.TeamBId);
        });

        b.Entity<Prediction>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.HasOne(x => x.User).WithMany(x => x.Predictions)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Match).WithMany(x => x.Predictions)
                .HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PredictedWinnerTeam).WithMany()
                .HasForeignKey(x => x.PredictedWinnerTeamId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.MatchId }).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.MatchId);
        });

        b.Entity<PointSetting>(e => e.HasKey(x => x.Key));

        b.Entity<PointTransaction>(e =>
        {
            e.Property(x => x.Reason).HasConversion<string>().HasMaxLength(32);
            e.HasOne(x => x.User).WithMany(x => x.PointTransactions)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        b.Entity<Reward>(e =>
        {
            e.HasIndex(x => x.OrderIndex);
            e.HasIndex(x => x.RequiredPoints);
        });

        b.Entity<RewardRequest>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.HasOne(x => x.User).WithMany(x => x.RewardRequests)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Reward).WithMany(x => x.Requests)
                .HasForeignKey(x => x.RewardId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.RewardId }).IsUnique();
            e.HasIndex(x => x.Status);
        });

        b.Entity<Stream>(e =>
        {
            e.HasOne(x => x.Tournament).WithMany(x => x.Streams)
                .HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.IsActive);
        });

        b.Entity<StreamView>(e =>
        {
            e.HasOne(x => x.User).WithMany(x => x.StreamViews)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Stream).WithMany(x => x.Views)
                .HasForeignKey(x => x.StreamId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.StreamId }).IsUnique();
        });
    }
}
