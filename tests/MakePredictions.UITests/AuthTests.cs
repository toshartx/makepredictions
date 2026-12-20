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
        var login = new LoginPage(Page);
        await login.LoginAsync("player", "player123");

        var header = new HeaderComponent(Page);
        Assert.That(await header.GetNickAsync(), Is.EqualTo("Стальной Волк"));
    }

    [Test]
    public async Task Login_InvalidPassword_ShowsError()
    {
        var login = new LoginPage(Page);
        await login.LoginExpectErrorAsync("player", "wrong", "invalid");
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
        var login = new LoginPage(Page);
        await login.LoginAsync("player", "player123");

        await Page.GotoAsync("/admin");
        await Page.WaitForURLAsync("**/access-denied**");
        Assert.That(Page.Url, Does.Contain("/access-denied"));
    }
}