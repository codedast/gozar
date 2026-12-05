using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class WorkerAddressTests
{
    [Test]
    [Arguments("my-relay.workers.dev", "my-relay.workers.dev")]
    [Arguments("  https://My-Relay.Workers.dev/  ", "my-relay.workers.dev")]
    [Arguments("wss://relay.example.com/apiws", "relay.example.com")]
    [Arguments("https://relay.example.com:8443", "relay.example.com:8443")]
    public async Task AcceptsCommonForms(string input, string expected)
    {
        await Assert.That(GozarSettings.NormalizeWorker(input)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("")]
    [Arguments("not a host")]
    [Arguments("http://plain-http.example.com")]
    [Arguments("ftp://relay.example.com")]
    [Arguments("https://user:pass@relay.example.com")]
    [Arguments("https://127.0.0.1")]
    [Arguments("localhost")]
    public async Task RejectsInvalidOrUnsafe(string input)
    {
        await Assert.That(GozarSettings.NormalizeWorker(input)).IsNull();
    }

    [Test]
    public async Task BuiltInAlwaysFirst_CustomNotDuplicated()
    {
        var s = new GozarSettings { TelegramWorkers = ["mine.workers.dev", GozarSettings.BuiltInTelegramWorker] };
        var all = s.AllTelegramWorkers();
        await Assert.That(all[0]).IsEqualTo(GozarSettings.BuiltInTelegramWorker);
        await Assert.That(all.Count).IsEqualTo(2);
        await Assert.That(s.CustomTelegramWorker).IsEqualTo("mine.workers.dev");
    }
}
