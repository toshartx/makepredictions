using MakePredictions.Web.Data;
using MakePredictions.Web.Services;
using Xunit;

namespace MakePredictions.Web.Tests;

public class RewardsTests
{
    [Fact]
    public async Task Reward_Chain_Validation_Crud_And_Delete()
    {
        using var env = new TestDb();
        var service = env.NewRewards();

        Assert.Equal("validation.required", (await service.SaveAsync(null, " ", "/i.svg", 1, 50)).Error);
        Assert.Equal("validation.rewardQuantity", (await service.SaveAsync(null, "R", "/i.svg", 0, 50)).Error);
        Assert.Equal("validation.rewardThreshold", (await service.SaveAsync(null, "R", "/i.svg", 1, 0)).Error);
        Assert.Equal("validation.required", (await service.SaveAsync(null, "R", "", 1, 50)).Error);
        Assert.Equal("error.rewardNotFound", (await service.SaveAsync(999, "R", "/i.svg", 1, 50)).Error);

        var first = await service.SaveAsync(null, " Bronze ", "/r1.svg", 2, 50);
        Assert.True(first.Ok);
        Assert.Equal(1, first.Reward!.OrderIndex);
        Assert.Equal("admin.rewards.validation", (await service.SaveAsync(null, "Second", "/r2.svg", 1, 50)).Error);
        var second = await service.SaveAsync(null, "Silver", "/r2.svg", 3, 120);
        Assert.True(second.Ok);
        var third = await service.SaveAsync(null, "Gold", "/r3.svg", 3, 250);
        Assert.True(third.Ok);

        Assert.Equal("admin.rewards.validation", (await service.SaveAsync(second.Reward!.Id, "Silver", "/r2.svg", 3, 40)).Error);
        Assert.Equal("admin.rewards.validation", (await service.SaveAsync(second.Reward.Id, "Silver", "/r2.svg", 3, 300)).Error);
        var saved = await service.SaveAsync(second.Reward.Id, "Silver 2", "", 5, 130);
        Assert.True(saved.Ok);
        Assert.Equal(5, saved.Reward!.Quantity);
        Assert.Equal(130, saved.Reward.RequiredPoints);
        Assert.NotNull(await service.GetAsync(first.Reward.Id));
        Assert.Equal(3, (await service.GetAllAsync()).Count);

        var user = env.AddUser("player", balance: 130);
        Assert.Equal("error.rewardNotFound", (await service.RequestRewardAsync(user.Id, 999)).Error);
        Assert.Equal("error.userNotFound", (await service.RequestRewardAsync(999, first.Reward.Id)).Error);
        Assert.Equal("error.rewardLocked", (await service.RequestRewardAsync(user.Id, third.Reward!.Id)).Error);

        var chain = await service.GetChainForUserAsync(user.Id);
        Assert.Equal(RewardUiState.Available, chain[0].State);
        Assert.Equal(RewardUiState.Available, chain[1].State);
        Assert.Equal(RewardUiState.Locked, chain[2].State);
        Assert.Equal(RewardUiState.Locked, (await service.GetChainForUserAsync(999))[0].State);

        Assert.True((await service.RequestRewardAsync(user.Id, first.Reward.Id)).Ok);
        Assert.Equal("error.rewardRequested", (await service.RequestRewardAsync(user.Id, first.Reward.Id)).Error);
        Assert.Equal(RewardUiState.Requested, (await service.GetChainForUserAsync(user.Id))[0].State);

        var requests = await service.GetRequestsAsync(1, 15, RewardRequestStatus.Requested);
        Assert.Equal(1, requests.Total);
        Assert.Single(requests.Items);
        Assert.NotNull(requests.Items[0].Reward);
        Assert.NotNull(requests.Items[0].User);
        Assert.Equal(0, (await service.GetRequestsAsync(1, 15, RewardRequestStatus.Issued)).Total);

        var reqId = requests.Items[0].Id;
        Assert.Equal("error.requestNotFound", (await service.UpdateRequestStatusAsync(999, RewardRequestStatus.Issued)).Error);
        Assert.True((await service.UpdateRequestStatusAsync(reqId, RewardRequestStatus.Issued, " done ")).Ok);
        var issued = (await env.Db.RewardRequests.FindAsync(reqId))!;
        Assert.Equal(RewardRequestStatus.Issued, issued.Status);
        Assert.NotNull(issued.IssuedAt);
        Assert.Equal("done", issued.AdminComment);
        Assert.Equal(RewardUiState.Issued, (await service.GetChainForUserAsync(user.Id))[0].State);
        Assert.True((await service.UpdateRequestStatusAsync(reqId, RewardRequestStatus.Rejected)).Ok);
        Assert.Null((await env.Db.RewardRequests.FindAsync(reqId))!.IssuedAt);
        Assert.Equal(RewardUiState.Rejected, (await service.GetChainForUserAsync(user.Id))[0].State);

        Assert.Equal("admin.rewards.inUse", (await service.DeleteAsync(first.Reward.Id)).Error);
        Assert.Equal("error.rewardNotFound", (await service.DeleteAsync(999)).Error);
        Assert.True((await service.DeleteAsync(third.Reward!.Id)).Ok);
        Assert.Equal(2, (await service.GetAllAsync()).Count);
    }
}
