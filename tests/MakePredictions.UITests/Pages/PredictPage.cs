using System;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MakePredictions.UITests.Pages;

public sealed class PredictPage(IPage page)
{
    public async Task OpenAsync(int tournamentId)
    {
        await page.GotoAsync($"/tournaments/{tournamentId}/predict",
            new() { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 15000 });

        if (await page.Locator("text=Приём прогнозов закрыт").CountAsync() > 0)
            throw new InvalidOperationException("Приём прогнозов закрыт. Админ должен нажать «Открыть прогнозы».");
    }

    public async Task PickFirstWinnerInEachCardAsync()
    {
        var cards = page.Locator(".predict-card, .match-card");
        var count = await cards.CountAsync();
        if (count == 0)
            throw new InvalidOperationException("Нет карточек матчей (.predict-card/.match-card).");

        var selected = 0;
        for (var i = 0; i < count; i++)
        {
            var card = cards.Nth(i);
            var cardClass = await card.GetAttributeAsync("class") ?? "";
            if (cardClass.Contains("is-locked") || cardClass.Contains("is-reset") || cardClass.Contains("is-completed"))
                continue;

            var option = card.Locator(".pick-option:not(.is-disabled):not(.is-tbd)").First;
            if (await option.CountAsync() == 0)
                continue;

            var optionClass = await option.GetAttributeAsync("class") ?? "";
            if (!optionClass.Contains("is-selected"))
            {
                await option.ClickAsync(new() { Timeout = 5000 });
                await page.WaitForFunctionAsync(
                    "el => el.classList.contains('is-selected')",
                    await option.ElementHandleAsync(),
                    new() { Timeout = 3000 });
            }
            selected++;
        }

        if (selected == 0)
            throw new InvalidOperationException("Не найдено доступных опций для выбора. Проверьте, открыты ли прогнозы и есть ли матчи с обеими командами.");
    }

    public async Task ConfirmAsync()
    {
        var button = page.Locator(".confirm-bar button.btn-primary");
        await button.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 10000 });

        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline && !await button.IsEnabledAsync())
            await page.WaitForTimeoutAsync(100);

        if (!await button.IsEnabledAsync())
        {
            var cards = await page.Locator(".predict-card, .match-card").CountAsync();
            var selectedOptions = await page.Locator(".pick-option.is-selected").CountAsync();
            var disabledOptions = await page.Locator(".pick-option.is-disabled, .pick-option.is-tbd").CountAsync();
            throw new InvalidOperationException(
                $"Кнопка «Подтвердить прогнозы» disabled. Карточек: {cards}, выбрано: {selectedOptions}, disabled/tbd: {disabledOptions}.");
        }

        await button.ClickAsync(new() { Timeout = 10000 });
        await page.WaitForSelectorAsync(".alert-success, .predict-card.is-locked",
            new() { Timeout = 10000 });
    }
}