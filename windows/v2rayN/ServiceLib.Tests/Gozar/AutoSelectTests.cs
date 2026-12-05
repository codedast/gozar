using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class AutoSelectTests
{
    private static readonly string[] Order = ["a", "b", "c"];
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private static readonly DateTimeOffset LongAgo = Now - AutoSelect.MinSwitchInterval - TimeSpan.FromSeconds(1);

    [Test]
    public async Task Best_IgnoresFailures_KeepsOrderOnTies()
    {
        await AutoSelect.Best(new Dictionary<string, int> { ["a"] = -1, ["b"] = 300, ["c"] = 400 }, Order).Should().BeEqualTo("b");
        await AutoSelect.Best(new Dictionary<string, int> { ["a"] = 300, ["b"] = 300 }, Order).Should().BeEqualTo("a");
        await AutoSelect.Best(new Dictionary<string, int> { ["a"] = -1, ["b"] = 0 }, Order).Should().BeNull();
    }

    [Test]
    public async Task Switch_ImmediatelyOnFailure_OnlyForClearGainOtherwise()
    {
        await AutoSelect.ShouldSwitch("a", -1, "b", 900, Now, Now).Should().BeTrue();
        await AutoSelect.ShouldSwitch("a", 1000, "b", 600, LongAgo, Now).Should().BeTrue();
        await AutoSelect.ShouldSwitch("a", 1000, "b", 800, LongAgo, Now).Should().BeFalse();
        await AutoSelect.ShouldSwitch("a", 300, "b", 200, LongAgo, Now).Should().BeFalse();
        await AutoSelect.ShouldSwitch("a", 1000, "b", 600, Now - TimeSpan.FromSeconds(5), Now).Should().BeFalse();
        await AutoSelect.ShouldSwitch("a", -1, "a", 100, LongAgo, Now).Should().BeFalse();
        await AutoSelect.ShouldSwitch("a", -1, "b", -1, LongAgo, Now).Should().BeFalse();
    }

    [Test]
    public async Task ParseDelay_HandlesTextCells()
    {
        await AutoSelect.ParseDelay("123").Should().BeEqualTo(123);
        await AutoSelect.ParseDelay("-1").Should().BeEqualTo(-1);
        await AutoSelect.ParseDelay("Timeout").Should().BeNull();
    }
}
