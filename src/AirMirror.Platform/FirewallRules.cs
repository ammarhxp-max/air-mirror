namespace AirMirror.Platform;

public enum FirewallVerdict
{
    /// <summary>An enabled inbound Allow rule for exactly this program covers the Private profile, and no Block rule does.</summary>
    Allowed,
    /// <summary>No enabled inbound rule names this program for the Private profile.</summary>
    NoRule,
    /// <summary>An enabled inbound Block rule for this program covers the Private profile (Block beats Allow).</summary>
    Blocked,
}

public sealed record FirewallRuleView(string Name, bool Enabled, bool Allow, int Profiles, string? RemoteAddresses);

/// <summary>
/// Reads and edits Windows Defender Firewall rules for the receiver program only, through the firewall's own
/// automation objects. It never turns the firewall off, never edits a rule it did not create, and creates one
/// narrow rule: this program, Private networks, local subnet only.
/// </summary>
public static class FirewallRules
{
    public const string RuleName = "Air Mirror receiver";
    private const int ProfilePrivate = 0x2;       // NET_FW_PROFILE2_PRIVATE
    private const int ProfileAll = 0x7FFFFFFF;    // NET_FW_PROFILE2_ALL

    private static dynamic Policy() => Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!)!;

    public static FirewallVerdict Check(string programPath, out IReadOnlyList<FirewallRuleView> matching)
    {
        string full = Path.GetFullPath(programPath);
        var list = new List<FirewallRuleView>();
        dynamic policy = Policy();
        foreach (dynamic r in policy.Rules)
        {
            if ((int)r.Direction != 1) continue;                      // inbound only
            string? app = r.ApplicationName;
            if (string.IsNullOrEmpty(app)) continue;
            if (!string.Equals(Environment.ExpandEnvironmentVariables(app), full, StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(new FirewallRuleView((string)(r.Name ?? ""), (bool)r.Enabled, (int)r.Action == 1, (int)r.Profiles, (string?)r.RemoteAddresses));
        }
        matching = list;
        static bool Covers(FirewallRuleView v) => v.Enabled && (v.Profiles == ProfileAll || (v.Profiles & ProfilePrivate) != 0);
        if (list.Any(v => Covers(v) && !v.Allow)) return FirewallVerdict.Blocked;
        if (list.Any(v => Covers(v) && v.Allow)) return FirewallVerdict.Allowed;
        return FirewallVerdict.NoRule;
    }

    /// <summary>Needs administrator rights. Replaces any earlier "Air Mirror receiver" rule so a moved install never leaves a stale one.</summary>
    public static void AddReceiverRule(string programPath)
    {
        string full = Path.GetFullPath(programPath);
        if (!File.Exists(full)) throw new FileNotFoundException("Receiver program not found.", full);
        RemoveReceiverRule();
        dynamic policy = Policy();
        dynamic rule = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule", throwOnError: true)!)!;
        rule.Name = RuleName;
        rule.Description = "Lets your iPhone reach the Air Mirror receiver on your home (Private) network only. Added by Air Mirror; safe to remove.";
        rule.ApplicationName = full;
        rule.Direction = 1;                    // inbound
        rule.Action = 1;                       // allow
        rule.Profiles = ProfilePrivate;
        rule.RemoteAddresses = "LocalSubnet";
        rule.Enabled = true;
        policy.Rules.Add(rule);
    }

    /// <summary>Needs administrator rights. Removes only rules named exactly "Air Mirror receiver".</summary>
    public static int RemoveReceiverRule()
    {
        dynamic policy = Policy();
        int removed = 0;
        while (removed < 20 && HasReceiverRule())
        {
            policy.Rules.Remove(RuleName);
            removed++;
        }
        return removed;
    }

    public static bool HasReceiverRule()
    {
        dynamic policy = Policy();
        foreach (dynamic r in policy.Rules) if ((string)r.Name == RuleName) return true;
        return false;
    }
}
