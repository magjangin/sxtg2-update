using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class SceneFlowTests
{
    [Theory]
    [InlineData("Renewal_Play")]
    [InlineData("renewal_play")]
    public void Classify_RenewalPlay_ResetsPointerWithoutLeavingCustomFlow(string sceneName)
    {
        var t = SceneFlow.Classify(sceneName);
        Assert.True(t.IsRenewalPlay);
        Assert.False(t.IsMusicSelect);
        Assert.False(t.LeavingCustomFlow);
        Assert.True(t.ResetSessionPointer);
    }

    [Theory]
    [InlineData("MainTitle")]
    [InlineData("ModeSelect_2021Xmas")]
    [InlineData("MusicSelect")]
    [InlineData("OuterSpace")]
    [InlineData("AdventureMap")]
    [InlineData("LicenseTest")]
    [InlineData("UnitySessionLobby")]
    [InlineData("StaffRoll")]
    public void Classify_ExitScenes_LeaveCustomFlowAndResetPointer(string sceneName)
    {
        var t = SceneFlow.Classify(sceneName);
        Assert.False(t.IsRenewalPlay);
        Assert.True(t.LeavingCustomFlow);
        Assert.True(t.ResetSessionPointer);
    }

    [Theory]
    [InlineData("Result")]
    [InlineData("result")]
    [InlineData("PlayLoading")]
    [InlineData("Sub_PlayLoading")]
    public void Classify_ResultAndPlayLoading_KeepCustomFlowButResetPointer(string sceneName)
    {
        var t = SceneFlow.Classify(sceneName);
        Assert.False(t.IsRenewalPlay);
        Assert.False(t.LeavingCustomFlow);
        Assert.True(t.ResetSessionPointer);
    }

    [Fact]
    public void Classify_LoadingOrNull_PreservesCustomFlowAndPointer()
    {
        var loading = SceneFlow.Classify("Loading");
        Assert.False(loading.IsRenewalPlay);
        Assert.False(loading.IsMusicSelect);
        Assert.False(loading.LeavingCustomFlow);
        Assert.False(loading.ResetSessionPointer);

        var empty = SceneFlow.Classify(null);
        Assert.False(empty.IsRenewalPlay);
        Assert.False(empty.IsMusicSelect);
        Assert.False(empty.LeavingCustomFlow);
        Assert.False(empty.ResetSessionPointer);
    }

    [Fact]
    public void Classify_MusicSelect_SetsIsMusicSelectFlag()
    {
        var t = SceneFlow.Classify("MusicSelect_Renewal");
        Assert.True(t.IsMusicSelect);
        Assert.True(t.LeavingCustomFlow);
        Assert.True(t.ResetSessionPointer);
    }
}
