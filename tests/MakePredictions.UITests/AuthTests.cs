using System.Threading.Tasks;
using MakePredictions.UITests.Pages;
using NUnit.Framework;

namespace MakePredictions.UITests;

[TestFixture]
public sealed class AuthTests : BaseTest
{
    [Test]
    public async Task Login_Player_ShowsNicknameAndBalance()
    {
        var register = new RegisterPage(Page);
        var (username, password, nickname) = await register.RegisterAsync();

        await Page.Context.ClearCookiesAsync();
        var login = new LoginPage(Page);
        await login.LoginAsync(username, password);

        var header = new HeaderComponent(Page);
        Assert.That(await header.GetNickAsync(), Is.EqualTo(nickname));
        Assert.That(await header.GetPointsAsync(), Does.Contain("0"));
    }

    [Test]
    public async Task Login_InvalidPassword_ShowsError()
    {
        var register = new RegisterPage(Page);
        var (username, _, _) = await register.RegisterAsync();

        await Page.Context.ClearCookiesAsync();
        var login = new LoginPage(Page);
        await login.LoginExpectErrorAsync(username, "wrong", "invalid");
        Assert.That(Page.Url, Does.Contain("error=invalid"));
    }

    [Test]
    public async Task AdminPage_WithoutAuth_RedirectsToLogin()
    {
        await Page.GotoAsync("/admin");
        await Page.WaitForURLAsync("**/login**");
        Assert.That(Page.Url, Does.Contain("/login"));
    }

    [Test]
    public async Task AdminPage_AsPlayer_RedirectsToAccessDenied()
    {
        var register = new RegisterPage(Page);
        await register.RegisterAsync();

        await Page.GotoAsync("/admin");
        await Page.WaitForURLAsync("**/access-denied**");
        Assert.That(Page.Url, Does.Contain("/access-denied"));
    }
}
