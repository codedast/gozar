using ServiceLib.Gozar;

namespace ServiceLib.Tests.Gozar;

public class KillSwitchTests
{
    [Test]
    public async Task Engage_AllowsTunnelLanAndOwnPrograms_ThenBlocksEverythingElse()
    {
        var script = KillSwitch.EngageScript([@"C:\Apps\gozar\gozar.exe", @"C:\Apps\gozar\bin\xray\xray.exe", @"C:\APPS\GOZAR\GOZAR.EXE"]);
        await Assert.That(script).Contains("-InterfaceAlias 'singbox_tun'");
        await Assert.That(script).Contains("LocalSubnet");
        await Assert.That(script).Contains(@"-Program 'C:\Apps\gozar\bin\xray\xray.exe'");
        // Same path in another case is one rule, not two.
        await Assert.That(script.Split("-Program ").Length - 1).IsEqualTo(2);
        // The block comes last, after every allow rule exists.
        await Assert.That(script.IndexOf("DefaultOutboundAction Block", StringComparison.Ordinal))
            .IsGreaterThan(script.LastIndexOf("New-NetFirewallRule", StringComparison.Ordinal));
    }

    [Test]
    public async Task Engage_QuotesPathsSafely()
    {
        var script = KillSwitch.EngageScript([@"C:\Users\O'Neil\gozar\gozar.exe"]);
        await Assert.That(script).Contains(@"'C:\Users\O''Neil\gozar\gozar.exe'");
    }

    [Test]
    public async Task Release_RestoresSavedActions_AndDefaultsUnknownToAllow()
    {
        var saved = new Dictionary<string, string> { ["Domain"] = "Block", ["Private"] = "NotConfigured", ["Public"] = "Evil; Remove-Item" };
        var script = KillSwitch.ReleaseScript(saved);
        await Assert.That(script).Contains("Remove-NetFirewallRule -Group 'gozar kill switch'");
        await Assert.That(script).Contains("-Profile Domain -DefaultOutboundAction Block");
        await Assert.That(script).Contains("-Profile Private -DefaultOutboundAction NotConfigured");
        await Assert.That(script).Contains("-Profile Public -DefaultOutboundAction Allow");
        await Assert.That(script).DoesNotContain("Evil");
    }

    [Test]
    public async Task Release_WithoutSnapshot_UsesWindowsDefault()
    {
        var script = KillSwitch.ReleaseScript(null);
        foreach (var profile in KillSwitch.Profiles)
        {
            await Assert.That(script).Contains($"-Profile {profile} -DefaultOutboundAction Allow");
        }
    }

    [Test]
    public async Task ParseQuery_ReadsActionsAndFirewallState()
    {
        var (actions, allEnabled) = KillSwitch.ParseQuery("Domain|True|NotConfigured\r\nPrivate|True|Allow\r\nPublic|True|Block\r\n");
        await Assert.That(allEnabled).IsTrue();
        await Assert.That(actions["Public"]).IsEqualTo("Block");

        var (_, oneOff) = KillSwitch.ParseQuery("Domain|True|Allow\nPrivate|False|Allow\nPublic|True|Allow");
        await Assert.That(oneOff).IsFalse();

        var (_, missing) = KillSwitch.ParseQuery("Domain|True|Allow\nPublic|True|Allow");
        await Assert.That(missing).IsFalse();
    }
}
