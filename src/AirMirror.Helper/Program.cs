using AirMirror.Platform;

namespace AirMirror.Helper;

/// <summary>
/// The only part of Air Mirror that ever runs with administrator rights. It performs exactly one of three actions
/// and exits. It takes no free-form commands, never touches the firewall's on/off state, and only edits the one rule
/// named "Air Mirror receiver". The receiver's path is worked out from this program's own folder, never from an argument.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (!HelperProtocol.TryParse(args, out HelperCommand? cmd) || cmd is null)
            return Elevation.ExitBadArguments;

        try
        {
            switch (cmd.Verb)
            {
                case HelperVerb.SetCategory:
                {
                    NetworkInfo? net = NetworkProfiles.GetById(cmd.NetworkId);
                    if (net is null) return Elevation.ExitNotFound;                 // that network is no longer connected
                    if (net.Category == NetworkCategory.Domain) return Elevation.ExitFailed; // managed by an organization: never touched
                    NetworkProfiles.SetCategory(cmd.NetworkId, cmd.Category);
                    NetworkInfo? after = NetworkProfiles.GetById(cmd.NetworkId);
                    return after?.Category == cmd.Category ? Elevation.ExitOk : Elevation.ExitFailed;
                }
                case HelperVerb.AddFirewallRule:
                {
                    string receiver = AppPaths.ReceiverExe(AppContext.BaseDirectory);
                    if (!File.Exists(receiver)) return Elevation.ExitNotFound;
                    FirewallRules.AddReceiverRule(receiver);
                    return FirewallRules.HasReceiverRule() ? Elevation.ExitOk : Elevation.ExitFailed;
                }
                case HelperVerb.RemoveFirewallRule:
                    FirewallRules.RemoveReceiverRule();
                    return FirewallRules.HasReceiverRule() ? Elevation.ExitFailed : Elevation.ExitOk;
                default:
                    return Elevation.ExitBadArguments;
            }
        }
        catch (Exception)
        {
            return Elevation.ExitFailed;
        }
    }
}
