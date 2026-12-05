using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class ProxySnapshotTests
{
    [Test]
    public async Task IsSelf_RecognisesOnlyGozarsOwnPort()
    {
        await ProxySnapshot.IsSelf("127.0.0.1:20808", 20808).Should().BeTrue();
        await ProxySnapshot.IsSelf("http=127.0.0.1:20808;https=127.0.0.1:20808", 20808).Should().BeTrue();
        await ProxySnapshot.IsSelf("127.0.0.1:10808", 20808).Should().BeFalse();
        await ProxySnapshot.IsSelf(null, 20808).Should().BeFalse();
    }

    [Test]
    public async Task Settings_RoundTripSnapshot()
    {
        var s = new GozarSettings { SavedProxy = new ProxySnapshot(true, "127.0.0.1:10808", "<local>", null) };
        var json = JsonSerializer.Serialize(s);
        var back = JsonSerializer.Deserialize<GozarSettings>(json)!;
        await back.SavedProxy.Should().BeEqualTo(s.SavedProxy);
    }
}
