using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MakePredictions.UITests.Pages;

public sealed class ProfilePage(IPage page)
{
    public async Task OpenAsync() =>
        await page.GotoAsync("/profile", new() { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 15000 });

    // Узлы цепочки
    public ILocator AvailableNode => page.Locator(".glory-node.glory-available");
    public ILocator RequestedNode => page.Locator(".glory-node.glory-requested");
    public ILocator IssuedNode => page.Locator(".glory-node.glory-issued");

    // Детальная карточка выбранной награды
    public ILocator DetailAvailable => page.Locator(".glory-detail.glory-available");
    public ILocator RequestButton => page.Locator(".glory-detail.glory-available button.btn-primary");

    public async Task<bool> HasAvailableRewardAsync() =>
        await AvailableNode.CountAsync() > 0;

    public async Task SelectFirstAvailableAsync()
    {
        await AvailableNode.First.ClickAsync();
        await page.WaitForSelectorAsync(".glory-detail.glory-available", new() { Timeout = 10000 });
    }

    public async Task RequestSelectedRewardAsync()
    {
        await page.WaitForSelectorAsync(".glory-detail.glory-available button.btn-primary", new() { Timeout = 10000 });
        await RequestButton.ClickAsync();
        // После запроса либо появится alert-success, либо узел станет requested/issued
        await page.WaitForSelectorAsync(
            ".alert-success, .glory-node.glory-requested, .glory-node.glory-issued, .glory-detail.glory-requested, .glory-detail.glory-issued",
            new() { Timeout = 10000 });
    }
}