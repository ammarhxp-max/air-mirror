using AirMirror.Core.Session;
using AirMirror.Platform;

namespace AirMirror.Tests;

/// <summary>
/// The helper's input language and the pieces around it. None of these tests start the helper or ask Windows
/// for administrator rights; they check what would be asked.
/// </summary>
public class HelperProtocolTests
{
    private static readonly Guid Net = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Fact]
    public void Commands_survive_a_round_trip_through_the_argument_list()
    {
        foreach (var c in new[]
        {
            new HelperCommand(HelperVerb.AddFirewallRule),
            new HelperCommand(HelperVerb.RemoveFirewallRule),
            new HelperCommand(HelperVerb.SetCategory, Net, NetworkCategory.Private),
            new HelperCommand(HelperVerb.SetCategory, Net, NetworkCategory.Public),
        })
        {
            Assert.True(HelperProtocol.TryParse(HelperProtocol.ToArguments(c), out var back));
            Assert.Equal(c, back);
        }
    }

    [Theory]
    [InlineData]                                                                        // nothing at all
    [InlineData("add-firewall-rule", "extra")]                                           // too many arguments
    [InlineData("remove-firewall-rule", "C:\\Windows\\System32\\cmd.exe")]               // a path can never be supplied
    [InlineData("ADD-FIREWALL-RULE")]                                                    // exact verb only
    [InlineData("set-category")]
    [InlineData("set-category", "11111111-2222-3333-4444-555555555555")]
    [InlineData("set-category", "11111111-2222-3333-4444-555555555555", "Domain")]       // never Domain
    [InlineData("set-category", "11111111-2222-3333-4444-555555555555", "Unknown")]
    [InlineData("set-category", "11111111-2222-3333-4444-555555555555", "Private", "x")]
    [InlineData("set-category", "not-a-guid", "Private")]
    [InlineData("set-category", "00000000-0000-0000-0000-000000000000", "Private")]      // an empty id is refused
    [InlineData("set-category", "{11111111-2222-3333-4444-555555555555}", "Private")]    // only the plain GUID form
    [InlineData("netsh", "advfirewall", "set", "allprofiles", "state", "off")]           // the firewall can't be switched off this way
    [InlineData("powershell", "-Command", "anything")]
    public void Anything_that_is_not_one_of_the_three_actions_is_refused(params string[] args)
    {
        Assert.False(HelperProtocol.TryParse(args, out var cmd));
        Assert.Null(cmd);
    }

    [Fact]
    public void Helper_and_receiver_are_found_relative_to_the_app_folder_only()
    {
        Assert.Equal(Path.Combine("X", "receiver", "airmirror-receiver.exe"), AppPaths.ReceiverExe("X"));
        Assert.Equal(Path.Combine("X", "AirMirror.Helper.exe"), AppPaths.HelperExe("X"));
    }
}

public class ElevatedActionsTests
{
    private static ElevatedActions With(Func<string, string[], int> run, List<string>? log = null) =>
        new(Path.Combine("app"), m => log?.Add(m), run);

    [Theory]
    [InlineData(0, ActionOutcome.Done)]
    [InlineData(Elevation.Declined, ActionOutcome.Declined)]
    [InlineData(3, ActionOutcome.Failed)]
    [InlineData(4, ActionOutcome.Failed)]
    [InlineData(2, ActionOutcome.Failed)]
    public async Task Exit_codes_map_to_outcomes(int code, ActionOutcome expected)
    {
        var a = With((_, _) => code);
        Assert.Equal(expected, await a.AddFirewallRule());
    }

    [Fact]
    public async Task Each_action_sends_only_its_own_whitelisted_arguments()
    {
        var seen = new List<string[]>();
        var a = With((_, args) => { seen.Add(args); return 0; });
        Guid g = Guid.NewGuid();
        await a.SetNetworkCategory(g, NetworkCategory.Private);
        await a.AddFirewallRule();
        await a.RemoveFirewallRule();
        Assert.Equal(new[] { "set-category", g.ToString("D"), "Private" }, seen[0]);
        Assert.Equal(new[] { "add-firewall-rule" }, seen[1]);
        Assert.Equal(new[] { "remove-firewall-rule" }, seen[2]);
        foreach (var args in seen) Assert.True(HelperProtocol.TryParse(args, out _));
    }

    [Fact]
    public async Task A_missing_helper_is_a_failure_not_a_crash_and_the_log_has_no_path()
    {
        var log = new List<string>();
        var a = With((exe, _) => throw new FileNotFoundException("nope", exe), log);
        Assert.Equal(ActionOutcome.Failed, await a.AddFirewallRule());
        Assert.DoesNotContain(log, l => l.Contains("app"));
    }
}

public class WindowsSystemProbeTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "airmirror-probe-" + Guid.NewGuid().ToString("N"));
    public WindowsSystemProbeTests() => Directory.CreateDirectory(Path.Combine(_dir, "receiver"));
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    [Fact]
    public void An_empty_install_reports_every_required_file_missing()
    {
        var missing = new WindowsSystemProbe(_dir).MissingFiles();
        Assert.Contains(Path.Combine("receiver", "airmirror-receiver.exe"), missing);
        Assert.Contains("AirMirror.Helper.exe", missing);
        Assert.Equal(WindowsSystemProbe.RequiredReceiverFiles.Length + 1, missing.Count);
    }

    [Fact]
    public void A_complete_install_reports_nothing_missing()
    {
        foreach (string f in WindowsSystemProbe.RequiredReceiverFiles) File.WriteAllBytes(Path.Combine(_dir, "receiver", f), new byte[1]);
        File.WriteAllBytes(Path.Combine(_dir, "AirMirror.Helper.exe"), new byte[1]);
        Assert.Empty(new WindowsSystemProbe(_dir).MissingFiles());
    }

    [Fact]
    public void One_missing_dll_is_named()
    {
        foreach (string f in WindowsSystemProbe.RequiredReceiverFiles.Skip(1)) File.WriteAllBytes(Path.Combine(_dir, "receiver", f), new byte[1]);
        File.WriteAllBytes(Path.Combine(_dir, "receiver", "airmirror-receiver.exe"), new byte[1]);
        File.Delete(Path.Combine(_dir, "receiver", "libplist-2.0.dll"));
        File.WriteAllBytes(Path.Combine(_dir, "AirMirror.Helper.exe"), new byte[1]);
        Assert.Equal(new[] { Path.Combine("receiver", "libplist-2.0.dll") }, new WindowsSystemProbe(_dir).MissingFiles());
    }
}
