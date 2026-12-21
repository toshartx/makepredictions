using System;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MakePredictions.UITests.Pages;

public sealed class RegisterPage(IPage page)
{
    public const string DefaultPassword = "Pass123!";

    private ILocator Username => page.Locator("input[name='username']");
    private ILocator Nickname => page.Locator("input[name='nickname']");
    private ILocator Email => page.Locator("input[name='email']");
    private ILocator Password => page.Locator("input[name='password']");
    private ILocator Submit => page.Locator("button[type='submit']");

    /// <summary>Registers a unique player and returns its credentials (the app signs the user in).</summary>
    public async Task<(string Username, string Password, string Nickname)> RegisterAsync(string prefix = "u")
    {
        var suffix = $"{DateTime.UtcNow:HHmmssfff}{Random.Shared.Next(100, 999)}";
        var username = $"{prefix}{suffix}";
        var nickname = $"Tester{suffix[^6..]}";

        await page.GotoAsync("/register", new() { WaitUntil = WaitUntilState.NetworkIdle, Timeout = 15000 });
        await Username.FillAsync(username);
        await Nickname.FillAsync(nickname);
        await Email.FillAsync($"{username}@example.com");
        await Password.FillAsync(DefaultPassword);

        await Task.WhenAll(
            page.WaitForURLAsync(url => !url.Contains("/register"), new() { Timeout = 15000, WaitUntil = WaitUntilState.Commit }),
            Submit.ClickAsync()
        );
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        return (username, DefaultPassword, nickname);
    }
}
