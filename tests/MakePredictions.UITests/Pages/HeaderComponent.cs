using System.Threading.Tasks;
using Microsoft.Playwright;

namespace MakePredictions.UITests.Pages;

public sealed class HeaderComponent(IPage page)
{
    public ILocator Nick => page.Locator(".user-nick");
    public ILocator Points => page.Locator(".user-points");
    public ILocator Logout => page.Locator(".logout-form button");
    public ILocator LangEn => page.Locator(".lang-switch a", new() { HasTextString = "EN" });

    public async Task<string?> GetNickAsync() => await Nick.TextContentAsync();
    public async Task<string?> GetPointsAsync() => await Points.TextContentAsync();
}