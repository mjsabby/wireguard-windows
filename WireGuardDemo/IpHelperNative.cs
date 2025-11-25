using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;

namespace WireGuardDemo;

/// <summary>
/// P/Invoke declarations for iphlpapi.dll (Windows IP Helper API)
/// </summary>
public static unsafe class IpHelperNative
{
    private const string IpHlpApiDll = "iphlpapi.dll";

    #region IP Address Management

    /// <summary>
    /// Initializes a unicast IP address entry
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern void InitializeUnicastIpAddressEntry(out MibUnicastIpAddressRow row);

    /// <summary>
    /// Creates a unicast IP address entry
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint CreateUnicastIpAddressEntry(ref MibUnicastIpAddressRow row);

    /// <summary>
    /// Deletes a unicast IP address entry
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint DeleteUnicastIpAddressEntry(ref MibUnicastIpAddressRow row);

    [StructLayout(LayoutKind.Sequential)]
    public struct MibUnicastIpAddressRow
    {
        public SockAddrInet Address;
        public ulong InterfaceLuid;
        public uint InterfaceIndex;
        public byte PrefixOrigin;
        public byte SuffixOrigin;
        public byte ValidLifetime;
        public byte PreferredLifetime;
        public byte OnLinkPrefixLength;
        public byte SkipAsSource;
        public byte DadState;
        public uint ScopeId;
        public long CreationTimeStamp;
    }

    [StructLayout(LayoutKind.Explicit, Size = 28)]
    public struct SockAddrInet
    {
        [FieldOffset(0)]
        public AddressFamily Family;

        // IPv4
        [FieldOffset(2)]
        public ushort Port;
        [FieldOffset(4)]
        public uint IPv4Address;

        // IPv6
        [FieldOffset(2)]
        public ushort Port6;
        [FieldOffset(4)]
        public uint FlowInfo;
        [FieldOffset(8)]
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] IPv6Address;
        [FieldOffset(24)]
        public uint ScopeId;

        public static SockAddrInet FromIPAddress(IPAddress address)
        {
            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                return new SockAddrInet
                {
                    Family = AddressFamily.InterNetwork,
                    IPv4Address = BitConverter.ToUInt32(address.GetAddressBytes(), 0)
                };
            }
            else
            {
                return new SockAddrInet
                {
                    Family = AddressFamily.InterNetworkV6,
                    IPv6Address = address.GetAddressBytes()
                };
            }
        }
    }

    #endregion

    #region IP Interface Management

    /// <summary>
    /// Gets an IP interface entry
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint GetIpInterfaceEntry(ref MibIpInterfaceRow row);

    /// <summary>
    /// Sets an IP interface entry
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint SetIpInterfaceEntry(ref MibIpInterfaceRow row);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MibIpInterfaceRow
    {
        public AddressFamily Family;
        public ulong InterfaceLuid;
        public uint InterfaceIndex;
        public uint MaxReassemblySize;
        public ulong InterfaceIdentifier;
        public uint MinRouterAdvertisementInterval;
        public uint MaxRouterAdvertisementInterval;
        public byte AdvertisingEnabled;
        public byte ForwardingEnabled;
        public byte WeakHostSend;
        public byte WeakHostReceive;
        public byte UseAutomaticMetric;
        public byte UseNeighborUnreachabilityDetection;
        public byte ManagedAddressConfigurationSupported;
        public byte OtherStatefulConfigurationSupported;
        public byte AdvertiseDefaultRoute;
        public byte RouterDiscoveryBehavior;
        public uint DadTransmits;
        public uint BaseReachableTime;
        public uint RetransmitTime;
        public uint PathMtuDiscoveryTimeout;
        public byte LinkLocalAddressBehavior;
        public uint LinkLocalAddressTimeout;
        public uint ZoneIndices0, ZoneIndices1, ZoneIndices2, ZoneIndices3,
                    ZoneIndices4, ZoneIndices5, ZoneIndices6, ZoneIndices7,
                    ZoneIndices8, ZoneIndices9, ZoneIndices10, ZoneIndices11,
                    ZoneIndices12, ZoneIndices13, ZoneIndices14, ZoneIndices15;
        public uint SitePrefixLength;
        public uint Metric;
        public uint NlMtu;
        public byte Connected;
        public byte SupportsWakeUpPatterns;
        public byte SupportsNeighborDiscovery;
        public byte SupportsRouterDiscovery;
        public uint ReachableTime;
        public byte TransmitOffload;
        public byte ReceiveOffload;
        public byte DisableDefaultRoutes;
    }

    #endregion

    #region Route Management

    /// <summary>
    /// Creates an IP forward entry (route)
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint CreateIpForwardEntry2(ref MibIpForwardRow2 row);

    /// <summary>
    /// Deletes an IP forward entry (route)
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint DeleteIpForwardEntry2(ref MibIpForwardRow2 row);

    [StructLayout(LayoutKind.Sequential)]
    public struct MibIpForwardRow2
    {
        public ulong InterfaceLuid;
        public uint InterfaceIndex;
        public IpAddressPrefix DestinationPrefix;
        public SockAddrInet NextHop;
        public byte SitePrefixLength;
        public uint ValidLifetime;
        public uint PreferredLifetime;
        public uint Metric;
        public byte Protocol;
        public byte Loopback;
        public byte AutoconfigureAddress;
        public byte Publish;
        public byte Immortal;
        public uint Age;
        public byte Origin;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct IpAddressPrefix
    {
        public SockAddrInet Prefix;
        public byte PrefixLength;
    }

    #endregion

    #region DNS Configuration

    /// <summary>
    /// Sets DNS settings for an interface (Windows 10 1809+)
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint SetInterfaceDnsSettings(
        Guid interfaceGuid,
        ref DnsInterfaceSettings settings);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DnsInterfaceSettings
    {
        public uint Version;
        public ulong Flags;
        public string Domain;
        public string NameServer;
        public string SearchList;
        public uint RegistrationEnabled;
        public uint RegisterAdapterName;
        public uint EnableLLMNR;
        public uint QueryAdapterName;
        public string ProfileNameServer;
    }

    #endregion

    #region Utility

    /// <summary>
    /// Converts LUID to interface GUID
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint ConvertInterfaceLuidToGuid(ref ulong interfaceLuid, out Guid interfaceGuid);

    /// <summary>
    /// Converts interface GUID to LUID
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint ConvertInterfaceGuidToLuid(ref Guid interfaceGuid, out ulong interfaceLuid);

    /// <summary>
    /// Gets the index of an interface from its LUID
    /// </summary>
    [DllImport(IpHlpApiDll, SetLastError = true)]
    public static extern uint ConvertInterfaceLuidToIndex(ref ulong interfaceLuid, out uint interfaceIndex);

    #endregion
}
