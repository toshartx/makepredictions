using System;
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
        if (await admin.OpenPredictionsButton.IsVisibleAsync())
        {
            await admin.OpenPredictionsButton.ClickAsync();
            await Page.WaitForSelectorAsync("button:has-text('Закрыть прогнозы')", new() { Timeout = 10000 });
        }

        // 2. Выйти
        await new HeaderComponent(Page).Logout.ClickAsync();
        await Page.WaitForURLAsync(url => !url.Contains("/admin"), new() { Timeout = 15000, WaitUntil = WaitUntilState.Commit });

        // 3. Зарегистрировать нового игрока
        var unique = $"u{DateTime.UtcNow:HHmmssfff}";
        const string password = "Pass123!";
        await Page.GotoAsync("/register", new() { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 15000 });
        await Page.Locator("input[name='username']").FillAsync(unique);
        await Page.Locator("input[name='password']").FillAsync(password);
        if (await Page.Locator("input[name='nickname']").CountAsync() > 0)
            await Page.Locator("input[name='nickname']").FillAsync(unique);
        if (await Page.Locator("input[name='email']").CountAsync() > 0)
            await Page.Locator("input[name='email']").FillAsync($"{unique}@example.com");
        await Task.WhenAll(
            Page.WaitForURLAsync(url => !url.Contains("/register"), new() { Timeout = 15000, WaitUntil = WaitUntilState.Commit }),
            Page.Locator("button[type='submit']").ClickAsync()
        );
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // 4. Сделать и подтвердить прогнозы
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