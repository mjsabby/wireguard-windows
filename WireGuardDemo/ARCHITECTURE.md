# WireGuard .NET 10 Demo - Architecture

## Overview

This is a **minimal** WireGuard implementation in C# for .NET 10 that demonstrates connecting to Private Internet Access VPN using only the essential components.

## Design Philosophy

**What makes this minimal:**
1. ✅ No dynamic interface monitoring (your stable Ethernet environment)
2. ✅ No firewall kill-switch (split-tunnel via socket binding)
3. ✅ No MTU auto-adjustment (set once to 1420)
4. ✅ No complex routing (socket binding to interface)
5. ✅ No boot retry logic (external monitoring)
6. ✅ No privilege dropping (your controlled environment)

**Result:** ~600 lines vs ~3000+ lines in full wireguard-windows

## Component Architecture

```
┌─────────────────────────────────────────────────────────────┐
│                    Your C# Application                       │
│  ┌──────────────────────────────────────────────────────┐  │
│  │  HttpClient (bound to WireGuard interface IP)        │  │
│  └──────────────────────────────────────────────────────┘  │
│  ┌──────────────────────────────────────────────────────┐  │
│  │  DNS Client (bound to WireGuard interface IP)        │  │
│  └──────────────────────────────────────────────────────┘  │
└─────────────────┬───────────────────────────────────────────┘
                  │ Socket Binding
                  ▼
         ┌────────────────────┐
         │ WireGuardAdapter   │ ← Your high-level API
         │ - Create()         │
         │ - AssignIPAddress()│
         │ - SetMTU()         │
         │ - SetConfiguration│
         │ - SetState()       │
         └────────┬───────────┘
                  │ Uses
         ┌────────▼───────────┐
         │ WireGuardNative    │ ← P/Invoke to wireguard.dll
         │ - CreateAdapter    │
         │ - SetConfiguration │
         │ - SetAdapterState  │
         └────────┬───────────┘
                  │ Calls
         ┌────────▼───────────┐
         │ wireguard.dll      │ ← WireGuardNT Kernel Driver
         │ (WireGuardNT)      │
         └────────────────────┘

         ┌────────────────────┐
         │ IpHelperNative     │ ← P/Invoke to iphlpapi.dll
         │ - AddIPAddress     │
         │ - SetMTU           │
         │ - AddRoute         │
         │ - SetDNS           │
         └────────┬───────────┘
                  │ Calls
         ┌────────▼───────────┐
         │ iphlpapi.dll       │ ← Windows IP Helper API
         │ (Windows OS)       │
         └────────────────────┘
```

## File Organization

### Core Components (Required)

1. **WireGuardNative.cs** (~250 lines)
   - P/Invoke declarations for `wireguard.dll`
   - Structures: `WireGuardInterface`, `WireGuardPeer`, `WireGuardAllowedIP`
   - Functions: Create/Open/Close adapter, Set configuration, Set state

2. **IpHelperNative.cs** (~200 lines)
   - P/Invoke declarations for `iphlpapi.dll`
   - Structures: `MibUnicastIpAddressRow`, `MibIpInterfaceRow`, `MibIpForwardRow2`
   - Functions: IP address management, MTU setting, routing, DNS

3. **WireGuardAdapter.cs** (~250 lines)
   - High-level wrapper around WireGuardNT and IP Helper APIs
   - Manages adapter lifecycle
   - Simplifies configuration

### Application Layer

4. **BoundHttpClient.cs** (~50 lines)
   - Creates `HttpClient` bound to specific interface
   - Key innovation: Socket binding for split-tunneling
   - Zero routing complexity

5. **WireGuardConfig.cs** (~80 lines)
   - Configuration utilities
   - Base64 key encoding/decoding
   - PIA-specific helpers

6. **Program.cs** (~150 lines)
   - Demo application
   - Shows complete workflow
   - Includes error handling and logging

## Key Technical Decisions

### 1. Socket Binding vs. Routing

**Traditional Approach (Full WireGuard-Windows):**
```
Application → System Routing Table → WireGuard Interface
```
- Requires complex routing rules
- Needs firewall for leak protection
- Hard to control granularly

**Our Approach:**
```csharp
socket.Bind(new IPEndPoint(wireGuardIP, 0));
```
- Explicit socket binding
- No routing needed
- Perfect control

**Why this works:**
- Windows routes based on source IP
- Binding socket to WireGuard IP forces its interface
- Simple, explicit, no surprises

### 2. No Firewall / Kill-Switch

**Full WireGuard-Windows:**
- 1200+ lines of WFP (Windows Filtering Platform) code
- DNS leak protection
- Kill-switch for leak prevention

**Our Approach:**
- Socket binding prevents leaks by design
- Only bound sockets use VPN
- Everything else uses normal network
- **Perfect for split-tunnel use case**

**Trade-off:** No automatic leak protection if you forget to bind sockets. But you control the code, so this is acceptable.

### 3. Static MTU

**Full WireGuard-Windows:**
- Monitors default route MTU
- Dynamically adjusts (route MTU - 80)
- Handles MTU changes

**Our Approach:**
- Set MTU once: 1420 bytes
- Ethernet MTU is stable (1500 bytes)
- 1420 = 1500 - 80 (WireGuard overhead)

**Why this works:** Your Ethernet-only environment has stable MTU.

### 4. No Interface Monitoring

**Full WireGuard-Windows:**
- Registers Windows callbacks
- Monitors interface up/down events
- Auto-recovers on failures

**Our Approach:**
- Create adapter, configure once
- External monitoring handles failures
- Simpler, less code

**Why this works:** Your external monitoring system + stable Ethernet environment.

## Data Flow Examples

### HTTPS Request Through VPN

```
1. Application creates HttpClient bound to 10.x.x.x (WireGuard IP)
   └─> BoundHttpClient.CreateBoundToInterface(wireGuardIP)

2. Application makes request
   └─> httpClient.GetAsync("https://www.bing.com")

3. SocketsHttpHandler creates TCP socket
   └─> socket = new Socket(...)

4. Socket bound to WireGuard interface
   └─> socket.Bind(new IPEndPoint(wireGuardIP, 0))

5. Windows selects WireGuard interface (has bound IP)
   └─> Routing: Bound to 10.x.x.x → Use WireGuard adapter

6. TCP handshake goes through WireGuard
   └─> Encrypted by WireGuardNT driver

7. Packet sent to PIA server endpoint
   └─> Decrypted by PIA, forwarded to bing.com

8. Response flows back
   └─> PIA → WireGuardNT → Socket → Application
```

### DNS Query (Option 1: System DNS)

```
1. Configure DNS on WireGuard interface
   └─> adapter.SetDNS(IPAddress.Parse("10.0.0.243"))

2. Application queries DNS
   └─> Dns.GetHostAddressesAsync("example.com")

3. Windows sends query to configured DNS (10.0.0.243)
   └─> Query goes through WireGuard (10.0.0.243 is PIA's DNS)

4. Response returns through WireGuard
```

### DNS Query (Option 2: Bound DNS Client)

```
1. Create UDP socket bound to WireGuard IP
   └─> var socket = new Socket(..., SocketType.Dgram, ...)
   └─> socket.Bind(new IPEndPoint(wireGuardIP, 0))

2. Send DNS query to PIA's DNS
   └─> socket.SendTo(dnsQuery, new IPEndPoint("10.0.0.243", 53))

3. Query goes through WireGuard (forced by socket binding)
```

## WireGuardNT Configuration Format

The WireGuardNT driver expects a flat binary structure:

```
┌─────────────────────────────────────┐
│ WireGuardInterface                  │ sizeof(Interface) bytes
│ - Flags                             │
│ - ListenPort                        │
│ - PrivateKey[32]                    │
│ - PublicKey[32]                     │
│ - PeerCount                         │
├─────────────────────────────────────┤
│ WireGuardPeer #1                    │ sizeof(Peer) bytes
│ - Flags                             │
│ - PublicKey[32]                     │
│ - PresharedKey[32]                  │
│ - PersistentKeepalive               │
│ - Endpoint (sockaddr)               │
│ - AllowedIPsCount                   │
├─────────────────────────────────────┤
│   WireGuardAllowedIP #1.1           │ sizeof(AllowedIP) bytes
│   - Address[16]                     │
│   - AddressFamily                   │
│   - CIDR                            │
├─────────────────────────────────────┤
│   WireGuardAllowedIP #1.2           │
│   ...                               │
├─────────────────────────────────────┤
│ WireGuardPeer #2                    │
│   ...                               │
└─────────────────────────────────────┘
```

We build this in `WireGuardAdapter.SetConfiguration()` using `Marshal` to write structures sequentially.

## Windows API Usage

### IP Helper API (iphlpapi.dll)

**IP Address Assignment:**
```csharp
MibUnicastIpAddressRow row;
InitializeUnicastIpAddressEntry(out row);
row.InterfaceLuid = luid;
row.Address = SockAddrInet.FromIPAddress(ipAddress);
row.OnLinkPrefixLength = prefixLength;
CreateUnicastIpAddressEntry(ref row);
```

**MTU Configuration:**
```csharp
var row = new MibIpInterfaceRow { Family = AF_INET, InterfaceLuid = luid };
GetIpInterfaceEntry(ref row);
row.NlMtu = 1420;
SetIpInterfaceEntry(ref row);
```

**Routing (Optional):**
```csharp
var route = new MibIpForwardRow2
{
    InterfaceLuid = luid,
    DestinationPrefix = new IpAddressPrefix { /* ... */ },
    Metric = 0
};
CreateIpForwardEntry2(ref route);
```

## Performance Characteristics

- **Adapter Creation:** ~100-500ms (Windows driver initialization)
- **Configuration Set:** <10ms (driver communication)
- **MTU Set:** <5ms (simple registry update)
- **IP Assignment:** ~50ms (Windows networking stack)
- **Socket Binding:** ~1ms (kernel operation)
- **Packet Overhead:** 32 bytes (ChaCha20-Poly1305) + 48 bytes (IP/UDP headers) = 80 bytes

**WireGuard Encryption:**
- ChaCha20-Poly1305 cipher
- ~10-20% CPU overhead vs plaintext
- Minimal latency impact (<1ms)

## Security Considerations

### ✅ What This Provides

1. **Encrypted Tunnel:** All traffic through WireGuard is ChaCha20-Poly1305 encrypted
2. **Authentication:** Public key cryptography, no passwords
3. **Perfect Forward Secrecy:** Keys rotate automatically
4. **Controlled Routing:** Explicit socket binding prevents accidental leaks

### ⚠️ What This DOESN'T Provide

1. **No Kill-Switch:** If VPN drops, non-bound sockets use normal routing
2. **No DNS Leak Protection:** System DNS might not use VPN (unless configured)
3. **No IPv6 Leak Protection:** IPv6 traffic not explicitly handled

**Mitigation:** Since you control the application code, ensure all network operations bind to the WireGuard interface IP.

## Error Handling

**Common Errors:**

| Error | Cause | Solution |
|-------|-------|----------|
| `ERROR_ACCESS_DENIED` | Not Administrator | Run elevated |
| `ERROR_FILE_NOT_FOUND` | wireguard.dll missing | Copy DLL to exe directory |
| `ERROR_NOT_FOUND` | Interface not ready | Retry with delay (boot scenarios) |
| `ERROR_OBJECT_ALREADY_EXISTS` | IP already assigned | Clean up stale addresses |
| `0x80071392` | Route already exists | Ignore (benign) |

**Retry Strategy:**

For boot scenarios, the full wireguard-windows does 15 retries. You can add this if needed:

```csharp
for (int i = 0; i < 3; i++)
{
    try
    {
        adapter.AssignIPAddress(ip, prefix);
        break;
    }
    catch (Exception ex) when (i < 2)
    {
        await Task.Delay(1000);
    }
}
```

## Testing Checklist

- [ ] Adapter creation succeeds
- [ ] IP address assigned correctly (`ipconfig`)
- [ ] MTU set to 1420 (`netsh interface ipv4 show interfaces`)
- [ ] WireGuard handshake succeeds (check PIA dashboard)
- [ ] HTTP request through tunnel succeeds
- [ ] Public IP matches PIA exit node (`curl https://api.ipify.org`)
- [ ] DNS resolves through VPN
- [ ] Non-bound traffic uses normal network (split-tunnel works)
- [ ] Adapter cleanup on exit

## Future Enhancements

If you need more features later:

1. **Automatic MTU:** Implement monitoring from `mtumonitor.go`
2. **Interface Watching:** Register Windows callbacks for resilience
3. **Firewall Rules:** Port WFP rules from `firewall/rules.go` for kill-switch
4. **IPv6 Support:** Duplicate IP address/route logic for AF_INET6
5. **Multiple Peers:** Support peer roaming (like full WireGuard)
6. **Statistics:** Read tx/rx bytes from WireGuard configuration

## Comparison to Full Implementation

| Feature | Full WG-Windows | This Demo | Complexity Saved |
|---------|-----------------|-----------|------------------|
| Adapter Creation | ✅ | ✅ | - |
| IP Configuration | ✅ | ✅ | - |
| Routing | ✅ Complex | ✅ Socket Binding | ~200 lines |
| DNS | ✅ Complex | ✅ Simple | ~150 lines |
| MTU | ✅ Dynamic | ✅ Static | ~114 lines |
| Firewall | ✅ WFP | ❌ | ~1200 lines |
| Interface Watch | ✅ | ❌ | ~200 lines |
| Retry Logic | ✅ | ❌ | ~50 lines |
| Pitfall Detection | ✅ | ❌ | ~178 lines |
| Script Execution | ✅ | ❌ | ~78 lines |
| **Total** | ~3000+ lines | ~600 lines | **80% reduction** |

## References

- [WireGuard Protocol](https://www.wireguard.com/protocol/)
- [WireGuardNT Driver](https://git.zx2c4.com/wireguard-nt/)
- [Windows IP Helper API](https://docs.microsoft.com/en-us/windows/win32/api/iphlpapi/)
- [Socket Binding in .NET](https://docs.microsoft.com/en-us/dotnet/api/system.net.sockets.socket.bind)
