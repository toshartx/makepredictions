using System.Threading.Tasks;
using MakePredictions.UITests.Pages;
using Microsoft.Playwright;
using NUnit.Framework;

namespace MakePredictions.UITests;

[TestFixture]
public sealed class RewardTests : BaseTest
{
    [Test]
    public async Task RequestAvailableReward_OnceOnly()
    {
        // 1. Админом открыть прогнозы для турнира 1
        var login = new LoginPage(Page);
        await login.LoginAsync("admin", "admin123");

        var admin = new AdminTournamentPage(Page);
        await admin.OpenAsync(1);
        await admin.OpenPredictionsIfPossibleAsync();

        // 2. Новый игрок создаёт свои данные: подтверждает прогнозы и получает базовые очки
        await Page.Context.ClearCookiesAsync();
        var register = new RegisterPage(Page);
        await register.RegisterAsync();

        var predict = new PredictPage(Page);
        await predict.OpenAsync(1);
        await predict.PickFirstWinnerInEachCardAsync();
        await predict.ConfirmAsync();

        // 3. В профиле доступна награда; запрашиваем её один раз
        var profile = new ProfilePage(Page);
        await profile.OpenAsync();

        Assert.That(await profile.HasAvailableRewardAsync(), Is.True, "После прогнозов должна быть доступна первая награда");
        await profile.SelectFirstAvailableAsync();
        await profile.RequestSelectedRewardAsync();

        var requestedOrIssued = await profile.RequestedNode.CountAsync() + await profile.IssuedNode.CountAsync();
        Assert.That(requestedOrIssued, Is.GreaterThan(0), "Награда должна перейти в Requested/Issued");
        await Page.WaitForSelectorAsync(".glory-detail.glory-requested, .glory-detail.glory-issued",
            new() { Timeout = 10000 });
        Assert.That(await profile.RequestButton.CountAsync(), Is.EqualTo(0),
            "Повторный запрос той же награды должен быть недоступен");
    }
}
