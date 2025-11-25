using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using static WireGuardDemo.WireGuardNative;
using static WireGuardDemo.IpHelperNative;

namespace WireGuardDemo;

/// <summary>
/// Manages a WireGuard network adapter
/// </summary>
public unsafe class WireGuardAdapter : IDisposable
{
    private IntPtr _handle;
    private ulong _luid;
    private readonly string _name;

    public ulong LUID => _luid;
    public string Name => _name;
    public bool IsValid => _handle != IntPtr.Zero;

    private WireGuardAdapter(IntPtr handle, string name)
    {
        _handle = handle;
        _name = name;
        WireGuardGetAdapterLUID(_handle, out _luid);
    }

    /// <summary>
    /// Creates a new WireGuard adapter
    /// </summary>
    public static WireGuardAdapter Create(string name, Guid? requestedGuid = null)
    {
        IntPtr handle;
        if (requestedGuid.HasValue)
        {
            var guid = requestedGuid.Value;
            handle = WireGuardCreateAdapter(name, "WireGuard", &guid);
        }
        else
        {
            handle = WireGuardCreateAdapter(name, "WireGuard", null);
        }

        if (handle == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Failed to create WireGuard adapter: {Marshal.GetLastWin32Error()}");
        }

        var adapter = new WireGuardAdapter(handle, name);

        var version = WireGuardGetRunningDriverVersion();
        Console.WriteLine($"Created adapter '{name}' using WireGuardNT/{(version >> 16) & 0xFFFF}.{version & 0xFFFF}");

        return adapter;
    }

    /// <summary>
    /// Opens an existing WireGuard adapter
    /// </summary>
    public static WireGuardAdapter Open(string name)
    {
        var handle = WireGuardOpenAdapter(name);
        if (handle == IntPtr.Zero)
        {
            throw new InvalidOperationException($"Failed to open WireGuard adapter '{name}': {Marshal.GetLastWin32Error()}");
        }

        return new WireGuardAdapter(handle, name);
    }

    /// <summary>
    /// Configures the WireGuard tunnel
    /// </summary>
    public void SetConfiguration(byte[] privateKey, WireGuardPeerConfig[] peers)
    {
        if (privateKey.Length != 32)
            throw new ArgumentException("Private key must be 32 bytes", nameof(privateKey));

        // Calculate total configuration size
        int configSize = sizeof(WireGuardInterface);
        foreach (var peer in peers)
        {
            configSize += sizeof(WireGuardPeer);
            configSize += peer.AllowedIPs.Length * sizeof(WireGuardAllowedIP);
        }

        // Allocate unmanaged memory for config
        var configBuffer = Marshal.AllocHGlobal(configSize);
        try
        {
            var ptr = configBuffer;

            // Write interface
            var iface = new WireGuardInterface
            {
                Flags = InterfaceFlags.HasPrivateKey | InterfaceFlags.ReplacePeers,
                ListenPort = 0,
                PrivateKey = privateKey,
                PublicKey = new byte[32],
                PeerCount = (uint)peers.Length
            };
            Marshal.StructureToPtr(iface, ptr, false);
            ptr += sizeof(WireGuardInterface);

            // Write peers
            foreach (var peerConfig in peers)
            {
                var peer = new WireGuardPeer
                {
                    Flags = PeerFlags.HasPublicKey | PeerFlags.HasEndpoint | PeerFlags.ReplaceAllowedIPs,
                    PublicKey = peerConfig.PublicKey,
                    PresharedKey = new byte[32],
                    PersistentKeepalive = peerConfig.PersistentKeepalive,
                    Endpoint = peerConfig.Endpoint,
                    AllowedIPsCount = (uint)peerConfig.AllowedIPs.Length
                };

                if (peerConfig.PresharedKey != null && peerConfig.PresharedKey.Length == 32)
                {
                    peer.Flags |= PeerFlags.HasPresharedKey;
                    peer.PresharedKey = peerConfig.PresharedKey;
                }

                if (peerConfig.PersistentKeepalive > 0)
                {
                    peer.Flags |= PeerFlags.HasPersistentKeepalive;
                }

                Marshal.StructureToPtr(peer, ptr, false);
                ptr += sizeof(WireGuardPeer);

                // Write allowed IPs
                foreach (var allowedIp in peerConfig.AllowedIPs)
                {
                    Marshal.StructureToPtr(allowedIp, ptr, false);
                    ptr += sizeof(WireGuardAllowedIP);
                }
            }

            // Set configuration
            if (!WireGuardSetConfiguration(_handle, configBuffer.ToPointer(), (uint)configSize))
            {
                throw new InvalidOperationException($"Failed to set configuration: {Marshal.GetLastWin32Error()}");
            }

            Console.WriteLine($"Configured {peers.Length} peer(s)");
        }
        finally
        {
            Marshal.FreeHGlobal(configBuffer);
        }
    }

    /// <summary>
    /// Sets the adapter state (up or down)
    /// </summary>
    public void SetState(AdapterState state)
    {
        if (!WireGuardSetAdapterState(_handle, state))
        {
            throw new InvalidOperationException($"Failed to set adapter state: {Marshal.GetLastWin32Error()}");
        }
        Console.WriteLine($"Adapter state: {state}");
    }

    /// <summary>
    /// Assigns an IP address to the adapter
    /// </summary>
    public void AssignIPAddress(IPAddress address, byte prefixLength)
    {
        MibUnicastIpAddressRow row;
        InitializeUnicastIpAddressEntry(out row);

        row.InterfaceLuid = _luid;
        row.Address = IpHelperNative.SockAddrInet.FromIPAddress(address);
        row.OnLinkPrefixLength = prefixLength;
        row.DadState = 4; // Skip DAD (Duplicate Address Detection)

        var result = CreateUnicastIpAddressEntry(ref row);
        if (result != 0)
        {
            throw new InvalidOperationException($"Failed to assign IP address {address}/{prefixLength}: Error {result}");
        }

        Console.WriteLine($"Assigned IP: {address}/{prefixLength}");
    }

    /// <summary>
    /// Sets the MTU for the interface
    /// </summary>
    public void SetMTU(uint mtu, AddressFamily family = AddressFamily.InterNetwork)
    {
        var row = new MibIpInterfaceRow
        {
            Family = family,
            InterfaceLuid = _luid
        };

        var result = GetIpInterfaceEntry(ref row);
        if (result != 0)
        {
            throw new InvalidOperationException($"Failed to get interface entry: Error {result}");
        }

        row.NlMtu = mtu;
        row.SitePrefixLength = 0;

        result = SetIpInterfaceEntry(ref row);
        if (result != 0)
        {
            throw new InvalidOperationException($"Failed to set MTU: Error {result}");
        }

        Console.WriteLine($"Set MTU: {mtu}");
    }

    /// <summary>
    /// Adds a route through this interface
    /// </summary>
    public void AddRoute(IPAddress destination, byte prefixLength, IPAddress? nextHop = null)
    {
        var row = new MibIpForwardRow2
        {
            InterfaceLuid = _luid,
            DestinationPrefix = new IpAddressPrefix
            {
                Prefix = IpHelperNative.SockAddrInet.FromIPAddress(destination),
                PrefixLength = prefixLength
            },
            NextHop = nextHop != null
                ? IpHelperNative.SockAddrInet.FromIPAddress(nextHop)
                : new IpHelperNative.SockAddrInet
                {
                    Family = destination.AddressFamily
                },
            Metric = 0,
            Protocol = 3, // MIB_IPPROTO_NETMGMT
        };

        var result = CreateIpForwardEntry2(ref row);
        if (result != 0 && result != 0x80071392) // ERROR_OBJECT_ALREADY_EXISTS
        {
            throw new InvalidOperationException($"Failed to add route {destination}/{prefixLength}: Error {result:X}");
        }

        Console.WriteLine($"Added route: {destination}/{prefixLength}");
    }

    /// <summary>
    /// Sets DNS servers for this interface
    /// </summary>
    public void SetDNS(params IPAddress[] dnsServers)
    {
        var result = ConvertInterfaceLuidToGuid(ref _luid, out var guid);
        if (result != 0)
        {
            throw new InvalidOperationException($"Failed to convert LUID to GUID: Error {result}");
        }

        var nameServers = string.Join(",", dnsServers.Select(ip => ip.ToString()));

        var settings = new DnsInterfaceSettings
        {
            Version = 1,
            Flags = 0x8, // DNS_SETTING_NAMESERVER
            NameServer = nameServers
        };

        result = SetInterfaceDnsSettings(guid, ref settings);
        if (result != 0)
        {
            Console.WriteLine($"Warning: Failed to set DNS (error {result}), continuing anyway...");
        }
        else
        {
            Console.WriteLine($"Set DNS: {nameServers}");
        }
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            WireGuardCloseAdapter(_handle);
            _handle = IntPtr.Zero;
            Console.WriteLine($"Closed adapter '{_name}'");
        }
    }
}

/// <summary>
/// Configuration for a WireGuard peer
/// </summary>
public class WireGuardPeerConfig
{
    public required byte[] PublicKey { get; init; }
    public byte[]? PresharedKey { get; init; }
    public required WireGuardNative.SockAddrInet Endpoint { get; init; }
    public ushort PersistentKeepalive { get; init; }
    public required WireGuardAllowedIP[] AllowedIPs { get; init; }
}
