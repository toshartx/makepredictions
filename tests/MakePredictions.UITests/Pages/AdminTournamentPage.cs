using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MakePredictions.UITests.Pages;

public sealed class AdminTournamentPage(IPage page)
{
    public async Task OpenAsync(int id) => await page.GotoAsync($"/admin/tournaments/{id}");

    public ILocator OpenPredictionsButton => page.Locator("button", new() { HasTextString = "Открыть прогнозы" });
    public ILocator ClosePredictionsButton => page.Locator("button", new() { HasTextString = "Закрыть прогнозы" });
    public ILocator RegenerateButton => page.Locator("button", new() { HasTextString = "Перегенерировать" });
    public ILocator StatusButton(string text) => page.Locator("button", new() { HasTextString = text });

    public async Task OpenPredictionsIfPossibleAsync()
    {
        if (await OpenPredictionsButton.IsVisibleAsync())
            await OpenPredictionsButton.ClickAsync();
    }
}