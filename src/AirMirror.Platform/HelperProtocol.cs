namespace AirMirror.Platform;

public enum HelperVerb { SetCategory, AddFirewallRule, RemoveFirewallRule }

/// <summary>One whitelisted request to the elevated helper. There is no way to express anything else.</summary>
public sealed record HelperCommand(HelperVerb Verb, Guid NetworkId = default, NetworkCategory Category = NetworkCategory.Unknown);

/// <summary>
/// The only language the app and the elevated helper share. The app builds the argument list here and the helper
/// parses it here, strictly: an exact verb, an exact argument count, a GUID and Public/Private. Anything else is refused.
/// </summary>
public static class HelperProtocol
{
    public const string SetCategoryVerb = "set-category";
    public const string AddRuleVerb = "add-firewall-rule";
    public const string RemoveRuleVerb = "remove-firewall-rule";

    public static string[] ToArguments(HelperCommand c) => c.Verb switch
    {
        HelperVerb.SetCategory => new[] { SetCategoryVerb, c.NetworkId.ToString("D"), c.Category == NetworkCategory.Private ? "Private" : "Public" },
        HelperVerb.AddFirewallRule => new[] { AddRuleVerb },
        HelperVerb.RemoveFirewallRule => new[] { RemoveRuleVerb },
        _ => throw new ArgumentOutOfRangeException(nameof(c)),
    };

    public static bool TryParse(string[] args, out HelperCommand? command)
    {
        command = null;
        if (args is null || args.Length == 0) return false;

        switch (args[0])
        {
            case AddRuleVerb when args.Length == 1:
                command = new HelperCommand(HelperVerb.AddFirewallRule);
                return true;
            case RemoveRuleVerb when args.Length == 1:
                command = new HelperCommand(HelperVerb.RemoveFirewallRule);
                return true;
            case SetCategoryVerb when args.Length == 3:
                if (!Guid.TryParseExact(args[1], "D", out Guid id) || id == Guid.Empty) return false;
                NetworkCategory cat;
                if (string.Equals(args[2], "Private", StringComparison.OrdinalIgnoreCase)) cat = NetworkCategory.Private;
                else if (string.Equals(args[2], "Public", StringComparison.OrdinalIgnoreCase)) cat = NetworkCategory.Public;
                else return false;                     // never Domain, never anything else
                command = new HelperCommand(HelperVerb.SetCategory, id, cat);
                return true;
            default:
                return false;
        }
    }
}
