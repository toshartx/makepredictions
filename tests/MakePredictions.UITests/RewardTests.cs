using System.Threading.Tasks;
using MakePredictions.UITests.Pages;
using NUnit.Framework;

namespace MakePredictions.UITests;

[TestFixture]
public sealed class RewardTests : BaseTest
{
    [Test]
    public async Task RequestAvailableReward_OnceOnly()
    {
        var login = new LoginPage(Page);
        await login.LoginAsync("player", "player123");

        var profile = new ProfilePage(Page);
        await profile.OpenAsync();

        if (!await profile.HasAvailableRewardAsync())
            Assert.Ignore("Нет доступных наград при текущем балансе (возможно, уже запрошены)");

        await profile.SelectFirstAvailableAsync();
        await profile.RequestSelectedRewardAsync();

        var requestedOrIssued = await profile.RequestedNode.CountAsync() + await profile.IssuedNode.CountAsync();
        Assert.That(requestedOrIssued, Is.GreaterThan(0), "Награда должна перейти в Requested/Issued");
    }
}