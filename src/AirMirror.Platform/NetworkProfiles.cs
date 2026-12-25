using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace AirMirror.Platform;

public enum NetworkCategory { Public = 0, Private = 1, Domain = 2, Unknown = -1 }

/// <summary>One network Windows currently considers connected. Holds no personal data beyond the network's own name.</summary>
public sealed record NetworkInfo(Guid NetworkId, string Name, NetworkCategory Category, IReadOnlyList<Guid> AdapterIds);

/// <summary>
/// Reads (and, with administrator rights, changes) the Public/Private category of Windows networks through the
/// Network List Manager. Reading needs no elevation. Only the one network the caller names is ever changed.
/// </summary>
public static class NetworkProfiles
{
    public static IReadOnlyList<NetworkInfo> GetConnected()
    {
        var result = new List<NetworkInfo>();
        var mgr = (INetworkListManager)Activator.CreateInstance(Type.GetTypeFromCLSID(Nlm.ClsidNetworkListManager)!)!;
        IEnumNetworks nets = mgr.GetNetworks(Nlm.EnumConnected);
        while (nets.Next(1, out INetwork? n, out int fetched) == 0 && fetched == 1 && n is not null)
        {
            var adapters = new List<Guid>();
            IEnumNetworkConnections conns = n.GetNetworkConnections();
            while (conns.Next(1, out INetworkConnection? c, out int cf) == 0 && cf == 1 && c is not null)
                adapters.Add(c.GetAdapterId());
            result.Add(new NetworkInfo(n.GetNetworkId(), n.GetName(), ToCategory(n.GetCategory()), adapters));
        }
        return result;
    }

    /// <summary>
    /// The network the PC uses for ordinary traffic: found by asking Windows which local address it would use to
    /// reach an outside address (a routing lookup; the UDP "connect" sends nothing), then matching that address's
    /// adapter to a connected network. 192.0.2.1 is the documentation range, which is never a real host.
    /// </summary>
    public static NetworkInfo? GetPrimary()
    {
        IReadOnlyList<NetworkInfo> all = GetConnected();
        if (all.Count == 0) return null;
        IPAddress? local = null;
        try
        {
            using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            s.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
            local = ((IPEndPoint?)s.LocalEndPoint)?.Address;
        }
        catch (SocketException) { /* no route: fall through */ }

        if (local is not null)
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                bool has = ni.GetIPProperties().UnicastAddresses.Any(u => u.Address.Equals(local));
                if (!has || !Guid.TryParse(ni.Id, out Guid id)) continue;
                NetworkInfo? match = all.FirstOrDefault(n => n.AdapterIds.Contains(id));
                if (match is not null) return match;
            }
        }
        return all.Count == 1 ? all[0] : null;
    }

    public static NetworkInfo? GetById(Guid networkId) => GetConnected().FirstOrDefault(n => n.NetworkId == networkId);

    /// <summary>Needs administrator rights. Throws UnauthorizedAccessException or COMException if refused.</summary>
    public static void SetCategory(Guid networkId, NetworkCategory category)
    {
        if (category is not (NetworkCategory.Public or NetworkCategory.Private))
            throw new ArgumentOutOfRangeException(nameof(category), "Only Public and Private can be set.");
        var mgr = (INetworkListManager)Activator.CreateInstance(Type.GetTypeFromCLSID(Nlm.ClsidNetworkListManager)!)!;
        INetwork n = mgr.GetNetwork(networkId);
        n.SetCategory((int)category);
    }

    private static NetworkCategory ToCategory(int c) => c switch
    {
        0 => NetworkCategory.Public,
        1 => NetworkCategory.Private,
        2 => NetworkCategory.Domain,
        _ => NetworkCategory.Unknown,
    };
}

// --- Network List Manager COM interfaces (netlistmgr.h). Method order is the vtable order and must not change. ---
internal static class Nlm
{
    public static readonly Guid ClsidNetworkListManager = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");
    public const int EnumConnected = 1;   // NLM_ENUM_NETWORK_CONNECTED
}

[ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetworkListManager
{
    IEnumNetworks GetNetworks(int flags);
    INetwork GetNetwork(Guid networkId);
    IEnumNetworkConnections GetNetworkConnections();
    INetworkConnection GetNetworkConnection(Guid connectionId);
    [return: MarshalAs(UnmanagedType.VariantBool)] bool get_IsConnectedToInternet();
    [return: MarshalAs(UnmanagedType.VariantBool)] bool get_IsConnected();
    int GetConnectivity();
}

[ComImport, Guid("DCB00003-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface IEnumNetworks
{
    [return: MarshalAs(UnmanagedType.Interface)] object get__NewEnum();
    [PreserveSig] int Next(int count, [MarshalAs(UnmanagedType.Interface)] out INetwork? item, out int fetched);
    [PreserveSig] int Skip(int count);
    void Reset();
    IEnumNetworks Clone();
}

[ComImport, Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface IEnumNetworkConnections
{
    [return: MarshalAs(UnmanagedType.Interface)] object get__NewEnum();
    [PreserveSig] int Next(int count, [MarshalAs(UnmanagedType.Interface)] out INetworkConnection? item, out int fetched);
    [PreserveSig] int Skip(int count);
    void Reset();
    IEnumNetworkConnections Clone();
}

[ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetwork
{
    [return: MarshalAs(UnmanagedType.BStr)] string GetName();
    void SetName([MarshalAs(UnmanagedType.BStr)] string name);
    [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
    void SetDescription([MarshalAs(UnmanagedType.BStr)] string description);
    Guid GetNetworkId();
    int GetDomainType();
    IEnumNetworkConnections GetNetworkConnections();
    void GetTimeCreatedAndConnected(out uint createdLow, out uint createdHigh, out uint connectedLow, out uint connectedHigh);
    [return: MarshalAs(UnmanagedType.VariantBool)] bool get_IsConnectedToInternet();
    [return: MarshalAs(UnmanagedType.VariantBool)] bool get_IsConnected();
    int GetConnectivity();
    int GetCategory();
    void SetCategory(int category);
}

[ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetworkConnection
{
    INetwork GetNetwork();
    [return: MarshalAs(UnmanagedType.VariantBool)] bool get_IsConnectedToInternet();
    [return: MarshalAs(UnmanagedType.VariantBool)] bool get_IsConnected();
    int GetConnectivity();
    Guid GetConnectionId();
    Guid GetAdapterId();
    int GetDomainType();
}
