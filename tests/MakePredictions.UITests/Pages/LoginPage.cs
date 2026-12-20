using System;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MakePredictions.UITests.Pages;

public sealed class LoginPage(IPage page)
{
    private ILocator Username => page.Locator("input[name='username']");
    private ILocator Password => page.Locator("input[name='password']");
    private ILocator Submit => page.Locator("button[type='submit']");

    public async Task LoginAsync(string user, string pass)
    {
        await page.GotoAsync("/login", new() { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 15000 });
        await Username.FillAsync(user);
        await Password.FillAsync(pass);

        // Ждём навигацию после POST: либо ушли с /login, либо появился alert-error
        await Task.WhenAll(
            page.WaitForURLAsync(url => !url.Contains("/login"), new() { Timeout = 15000, WaitUntil = WaitUntilState.Commit }),
            Submit.ClickAsync()
        );
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    public async Task LoginExpectErrorAsync(string user, string pass, string error)
    {
        await page.GotoAsync("/login", new() { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 15000 });
        await Username.FillAsync(user);
        await Password.FillAsync(pass);

        await Task.WhenAll(
            page.WaitForURLAsync(url => url.Contains($"error={error}"), new() { Timeout = 15000, WaitUntil = WaitUntilState.Commit }),
            Submit.ClickAsync()
        );
    }
}