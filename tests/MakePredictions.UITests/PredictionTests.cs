using System.Threading.Tasks;
using MakePredictions.UITests.Pages;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MakePredictions.UITests;

[TestFixture]
public sealed class PredictionTests : BaseTest
{
    [Test]
    public async Task ConfirmPredictions_AwardsBasePoints()
    {
        // 1. Админом открыть прогнозы для турнира 1
        var login = new LoginPage(Page);
        await login.LoginAsync("admin", "admin123");

        var admin = new AdminTournamentPage(Page);
        await admin.OpenAsync(1);
        await admin.OpenPredictionsIfPossibleAsync();

        // 2. Зарегистрировать нового игрока (тест создаёт свои данные)
        await Page.Context.ClearCookiesAsync();
        var register = new RegisterPage(Page);
        await register.RegisterAsync();

        // 3. Сделать и подтвердить прогнозы
        var header = new HeaderComponent(Page);
        var before = await header.GetPointsAsync();

        var predict = new PredictPage(Page);
        await predict.OpenAsync(1);
        await predict.PickFirstWinnerInEachCardAsync();
        await predict.ConfirmAsync();

        var after = await header.GetPointsAsync();
        Assert.That(after, Is.Not.EqualTo(before), "Баланс должен увеличиться после подтверждения прогнозов");
    }
}
