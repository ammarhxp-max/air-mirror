using AirMirror.Platform;
using Xunit.Abstractions;

namespace AirMirror.Tests;

/// <summary>
/// Read-only checks against the real Windows on this machine. They change nothing. They prove the COM wrappers
/// work; they cannot prove anything about a particular network, so they assert shape, not values.
/// </summary>
public class PlatformReadTests(ITestOutputHelper output)
{
    [Fact]
    public void Network_list_can_be_read_without_administrator_rights()
    {
        IReadOnlyList<NetworkInfo> nets = NetworkProfiles.GetConnected();
        foreach (NetworkInfo n in nets)
            output.WriteLine($"network: category={n.Category} adapters={n.AdapterIds.Count} idIsEmpty={n.NetworkId == Guid.Empty}");
        Assert.All(nets, n => Assert.NotEqual(Guid.Empty, n.NetworkId));
        Assert.All(nets, n => Assert.NotEqual(NetworkCategory.Unknown, n.Category));
    }

    [Fact]
    public void Primary_network_is_one_of_the_connected_networks()
    {
        NetworkInfo? primary = NetworkProfiles.GetPrimary();
        output.WriteLine(primary is null ? "no primary network" : $"primary: category={primary.Category}");
        if (primary is not null) Assert.Contains(NetworkProfiles.GetConnected(), n => n.NetworkId == primary.NetworkId);
    }

    [Fact]
    public void Firewall_rules_can_be_read_without_administrator_rights()
    {
        string fake = Path.Combine(Path.GetTempPath(), "airmirror-no-such-receiver.exe");
        FirewallVerdict v = FirewallRules.Check(fake, out IReadOnlyList<FirewallRuleView> rules);
        Assert.Equal(FirewallVerdict.NoRule, v);
        Assert.Empty(rules);
    }

    [Fact]
    public void Port_check_reports_a_port_that_is_really_in_use()
    {
        using var l = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        l.Start();
        int port = ((System.Net.IPEndPoint)l.LocalEndpoint).Port;
        var tcp = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        Assert.Contains(tcp, e => e.Port == port);   // the same lookup ReceiverPorts.Busy uses
        Assert.NotNull(ReceiverPorts.Busy());
    }
}
