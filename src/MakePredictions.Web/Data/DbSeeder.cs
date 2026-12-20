using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MakePredictions.Web.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var hasher = services.GetRequiredService<PasswordHasher<AppUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        // Point settings.
        foreach (var (key, value, ru, _) in PointKeys.Defaults)
        {
            if (!await db.PointSettings.AnyAsync(s => s.Key == key))
            {
                db.PointSettings.Add(new PointSetting { Key = key, Value = value, Description = ru });
            }
        }

        await db.SaveChangesAsync();

        // Users.
        var admin = await EnsureUserAsync(db, hasher, "admin", "admin123", "Администратор", UserRole.Admin);
        var player = await EnsureUserAsync(db, hasher, "player", "player123", "Стальной Волк", UserRole.Player);

        // Teams.
        if (!await db.Teams.AnyAsync())
        {
            var defs = new[]
            {
                ("CKN", "CKN", "/images/teams/brs.svg", "Bear_01 (капитан)\nKuznetsov\nSokolov\nVolkov", "Ветераны танковых сражений. Играют в плотной обороне и любят затяжные раунды."),
                ("Masquerade", "MSQ", "/images/teams/fox.svg", "FoxFire (капитан)\nLisenko\nRyzhiy\nIskra", "Быстрая и агрессивная команда, известная смелыми фланговыми прорывами."),
                ("PWNZ", "PWNZ", "/images/teams/leg.svg", "Legatus (капитан)\nCenturion\nPretor\nAquila", "Дисциплинированный состав с отличной стрельбой на средней дистанции."),
                ("Black Division", "BD", "/images/teams/nst.svg", "Nordwind (капитан)\nSneg\nIceberg\nViking", "Хладнокровные стратеги. Особенно сильны на закрытых картах."),
                ("Красные Звёзды", "RST", "/images/teams/rst.svg", "Zvezda (капитан)\nKrasnov\nOrlov\nSokol", "Молодая команда с ярким стилем и высокой скоростью принятия решений."),
                ("Железный Фронт", "IRF", "/images/teams/irf.svg", "Frontovik (капитан)\nBronya\nStal\nMolot", "Тяжёлые танки, мощная броня и напор, который трудно остановить."),
                ("Тёмные Жнецы", "RPR", "/images/teams/rpr.svg", "Reaper (капитан)\nShadow\nGhost\nRaven", "Загадочный коллектив, специализирующийся на неожиданных тактиках."),
                ("Громовые Коты", "CAT", "/images/teams/cat.svg", "ThunderCat (капитан)\nMurzik\nBarsik\nRys", "Дружная команда с отличным чувством юмора и нестандартными решениями.")
            };

            foreach (var (name, tag, logo, roster, description) in defs)
            {
                db.Teams.Add(new Team
                {
                    Name = name,
                    Tag = tag,
                    LogoUrl = logo,
                    Roster = roster,
                    Description = description,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await db.SaveChangesAsync();
        }

        // Rewards chain.
        if (!await db.Rewards.AnyAsync())
        {
            db.Rewards.AddRange(
                new Reward { OrderIndex = 1, Title = "Бронзовый жетон", ImageUrl = "/images/rewards/reward-1.svg", Quantity = 3, RequiredPoints = 50, CreatedAt = DateTime.UtcNow },
                new Reward { OrderIndex = 2, Title = "Серебряный контейнер", ImageUrl = "/images/rewards/reward-2.svg", Quantity = 5, RequiredPoints = 120, CreatedAt = DateTime.UtcNow },
                new Reward { OrderIndex = 3, Title = "Золотой танк", ImageUrl = "/images/rewards/reward-3.svg", Quantity = 10, RequiredPoints = 250, CreatedAt = DateTime.UtcNow },
                new Reward { OrderIndex = 4, Title = "Легендарный набор", ImageUrl = "/images/rewards/reward-4.svg", Quantity = 20, RequiredPoints = 500, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        // Tournaments.
        if (!await db.Tournaments.AnyAsync())
        {
            var teams = await db.Teams.OrderBy(t => t.Id).Take(8).ToListAsync();
            if (teams.Count >= 8)
            {
                var start = DateTime.UtcNow.Date.AddDays(2).AddHours(18);
                var tournament = new Tournament
                {
                    Title = "Steel Cup 2026",
                    Description = "Главный летний турнир по танковым сражениям. Восемь сильнейших команд, Single Elimination, призовой фонд и живые трансляции.",
                    StartDate = start,
                    EndDate = start.AddDays(2).AddHours(4),
                    StageType = StageType.SingleStage,
                    Format = TournamentFormat.SingleElimination,
                    TeamCount = 8,
                    Status = TournamentStatus.Planned,
                    PointsForCorrectPrediction = 20,
                    CreatedAt = DateTime.UtcNow
                };
                db.Tournaments.Add(tournament);
                await db.SaveChangesAsync();

                for (var i = 0; i < teams.Count; i++)
                {
                    db.TournamentTeams.Add(new TournamentTeam
                    {
                        TournamentId = tournament.Id,
                        TeamId = teams[i].Id,
                        Seed = i + 1
                    });
                }

                await db.SaveChangesAsync();

                var bracketService = services.GetRequiredService<BracketService>();
                var result = await bracketService.GenerateAsync(tournament.Id);
                if (!result.Ok) logger.LogWarning("Seeder bracket generation failed: {Error}", result.Error);

                var tournament2 = new Tournament
                {
                    Title = "Iron League: Double Elimination",
                    Description = "Летняя лига с нижней сеткой. Каждая команда получает второй шанс, а прогнозы доступны на все матчи, включая нижнюю сетку.",
                    StartDate = start.AddDays(4),
                    EndDate = start.AddDays(7).AddHours(4),
                    StageType = StageType.SingleStage,
                    Format = TournamentFormat.DoubleElimination,
                    TeamCount = 8,
                    Status = TournamentStatus.Planned,
                    PointsForCorrectPrediction = 25,
                    CreatedAt = DateTime.UtcNow
                };
                db.Tournaments.Add(tournament2);
                await db.SaveChangesAsync();

                // Slightly different seeding order for variety.
                var order = new[] { 0, 7, 3, 4, 1, 6, 2, 5 };
                for (var i = 0; i < order.Length; i++)
                {
                    db.TournamentTeams.Add(new TournamentTeam
                    {
                        TournamentId = tournament2.Id,
                        TeamId = teams[order[i]].Id,
                        Seed = i + 1
                    });
                }

                await db.SaveChangesAsync();
                var result2 = await bracketService.GenerateAsync(tournament2.Id);
                if (!result2.Ok) logger.LogWarning("Seeder double-elim bracket generation failed: {Error}", result2.Error);

                // Seed stream.
                db.Streams.Add(new Stream
                {
                    Title = "Steel Cup 2026 — главный эфир",
                    EmbedUrl = "https://www.youtube.com/embed/aqz-KE-bpKQ",
                    TournamentId = tournament.Id,
                    IsActive = true,
                    PointsForView = 10,
                    CreatedAt = DateTime.UtcNow
                });
                await db.SaveChangesAsync();

                // Starting bonus and a couple of predictions for the demo player.
                var points = services.GetRequiredService<PointsService>();
                if (!await db.PointTransactions.AnyAsync(t => t.UserId == player.Id))
                {
                    await points.TryAwardAsync(
                        player.Id,
                        100,
                        PointReason.SeedBonus,
                        "Стартовый бонус демо-игрока",
                        "seed-bonus-player",
                        "Seed",
                        player.Id);
                }

                if (!await db.Predictions.AnyAsync(p => p.UserId == player.Id))
                {
                    var firstRound = await db.Matches
                        .Where(m => m.TournamentId == tournament.Id && m.BracketSide == BracketSide.Upper && m.Round == 1 && m.Status == MatchStatus.Ready)
                        .OrderBy(m => m.MatchNumber)
                        .Take(2)
                        .ToListAsync();
                    var draft = new Dictionary<int, int>();
                    foreach (var match in firstRound)
                    {
                        if (match.TeamAId is int a)
                            draft[match.Id] = a;
                    }

                    if (draft.Count > 0)
                    {
                        var predictionService = services.GetRequiredService<PredictionService>();
                        var saved = await predictionService.SavePredictionsAsync(player.Id, tournament.Id, draft);
                        if (!saved.Ok) logger.LogWarning("Seeder predictions failed: {Error}", saved.Error);
                    }
                }
            }
        }

        logger.LogInformation("Seed completed");
        _ = admin;
    }

    private static async Task<AppUser> EnsureUserAsync(
        AppDbContext db,
        PasswordHasher<AppUser> hasher,
        string username,
        string password,
        string nickname,
        UserRole role)
    {
        var normalized = username.ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedUsername == normalized);
        if (user is not null) return user;

        user = new AppUser
        {
            Username = username,
            NormalizedUsername = normalized,
            Nickname = nickname,
            Role = role,
            PreferredLanguage = "ru",
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
