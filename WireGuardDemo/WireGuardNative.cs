using System.Runtime.InteropServices;
using System.Net.Sockets;

namespace WireGuardDemo;

/// <summary>
/// P/Invoke declarations for wireguard.dll (WireGuardNT driver)
/// </summary>
public static unsafe class WireGuardNative
{
    private const string WireGuardDll = "wireguard.dll";

    #region Adapter Management

    /// <summary>
    /// Creates a new WireGuard adapter
    /// </summary>
    /// <param name="name">Adapter name (max 128 chars)</param>
    /// <param name="tunnelType">Type string (use "WireGuard")</param>
    /// <param name="requestedGUID">Optional GUID for deterministic adapter creation</param>
    /// <returns>Adapter handle or IntPtr.Zero on failure</returns>
    [DllImport(WireGuardDll, SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr WireGuardCreateAdapter(
        string name,
        string tunnelType,
        Guid* requestedGUID);

    /// <summary>
    /// Opens an existing WireGuard adapter by name
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern IntPtr WireGuardOpenAdapter(string name);

    /// <summary>
    /// Closes a WireGuard adapter handle
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern void WireGuardCloseAdapter(IntPtr adapter);

    /// <summary>
    /// Deletes the WireGuard driver if no adapters are in use
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern bool WireGuardDeleteDriver();

    /// <summary>
    /// Gets the LUID (Locally Unique Identifier) of the adapter
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern void WireGuardGetAdapterLUID(IntPtr adapter, out ulong luid);

    /// <summary>
    /// Gets the running WireGuardNT driver version
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern uint WireGuardGetRunningDriverVersion();

    #endregion

    #region Configuration

    public enum AdapterState : uint
    {
        Down = 0,
        Up = 1
    }

    public enum AdapterLogState : uint
    {
        Off = 0,
        On = 1,
        OnWithPrefix = 2
    }

    /// <summary>
    /// Sets the adapter state (up or down)
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern bool WireGuardSetAdapterState(IntPtr adapter, AdapterState state);

    /// <summary>
    /// Gets the current adapter state
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern bool WireGuardGetAdapterState(IntPtr adapter, out AdapterState state);

    /// <summary>
    /// Sets adapter logging state
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern bool WireGuardSetAdapterLogging(IntPtr adapter, AdapterLogState logState);

    /// <summary>
    /// Sets the WireGuard configuration (interface + peers)
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern bool WireGuardSetConfiguration(
        IntPtr adapter,
        void* config,
        uint configSize);

    /// <summary>
    /// Gets the current WireGuard configuration
    /// </summary>
    [DllImport(WireGuardDll, SetLastError = true)]
    public static extern bool WireGuardGetConfiguration(
        IntPtr adapter,
        void* config,
        ref uint configSize);

    #endregion

    #region Configuration Structures

    [Flags]
    public enum InterfaceFlags : uint
    {
        HasPublicKey = 1 << 0,
        HasPrivateKey = 1 << 1,
        HasListenPort = 1 << 2,
        ReplacePeers = 1 << 3
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WireGuardInterface
    {
        public InterfaceFlags Flags;
        public ushort ListenPort;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PrivateKey;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PublicKey;
        public uint PeerCount;
        private uint _padding;
    }

    [Flags]
    public enum PeerFlags : uint
    {
        HasPublicKey = 1 << 0,
        HasPresharedKey = 1 << 1,
        HasPersistentKeepalive = 1 << 2,
        HasEndpoint = 1 << 3,
        ReplaceAllowedIPs = 1 << 5,
        Remove = 1 << 6,
        UpdateOnly = 1 << 7
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WireGuardPeer
    {
        public PeerFlags Flags;
        private uint _reserved;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PublicKey;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
        public byte[] PresharedKey;
        public ushort PersistentKeepalive;
        private ushort _padding1;
        public SockAddrInet Endpoint;
        public ulong TxBytes;
        public ulong RxBytes;
        public ulong LastHandshake;
        public uint AllowedIPsCount;
        private uint _padding2;
    }

    [StructLayout(LayoutKind.Explicit, Size = 28)]
    public struct SockAddrInet
    {
        [FieldOffset(0)]
        public AddressFamily Family;

        // For IPv4 (AF_INET)
        [FieldOffset(2)]
        public ushort Port;
        [FieldOffset(4)]
        public uint IPv4Address;

        // For IPv6 (AF_INET6) - shares space with IPv4 but larger
        [FieldOffset(2)]
        public ushort Port6;
        [FieldOffset(4)]
        public uint FlowInfo;
        [FieldOffset(8)]
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] IPv6Address;
        [FieldOffset(24)]
        public uint ScopeId;

        public static SockAddrInet FromIPv4(System.Net.IPAddress address, ushort port)
        {
            var addr = new SockAddrInet
            {
                Family = AddressFamily.InterNetwork,
                Port = (ushort)System.Net.IPAddress.HostToNetworkOrder((short)port),
                IPv4Address = BitConverter.ToUInt32(address.GetAddressBytes(), 0)
            };
            return addr;
        }

        public static SockAddrInet FromIPv6(System.Net.IPAddress address, ushort port)
        {
            var addr = new SockAddrInet
            {
                Family = AddressFamily.InterNetworkV6,
                Port6 = (ushort)System.Net.IPAddress.HostToNetworkOrder((short)port),
                IPv6Address = address.GetAddressBytes(),
                FlowInfo = 0,
                ScopeId = 0
            };
            return addr;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct WireGuardAllowedIP
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] Address;
        public AddressFamily AddressFamily;
        public byte Cidr;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)]
        private byte[] _padding;

        public static WireGuardAllowedIP FromIPv4(System.Net.IPAddress address, byte cidr)
        {
            var allowedIp = new WireGuardAllowedIP
            {
                Address = new byte[16],
                AddressFamily = AddressFamily.InterNetwork,
                Cidr = cidr
            };
            address.GetAddressBytes().CopyTo(allowedIp.Address, 0);
            return allowedIp;
        }

        public static WireGuardAllowedIP FromIPv6(System.Net.IPAddress address, byte cidr)
        {
            var allowedIp = new WireGuardAllowedIP
            {
                Address = address.GetAddressBytes(),
                AddressFamily = AddressFamily.InterNetworkV6,
                Cidr = cidr
            };
            return allowedIp;
        }
    }

    #endregion
}
