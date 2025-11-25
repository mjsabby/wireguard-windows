# WireGuard .NET 10 Minimal Demo

This is a minimal .NET 10 application demonstrating how to create and use a WireGuard tunnel without the full complexity of wireguard-windows.

## What This Demo Does

1. **Creates** a WireGuard network adapter using WireGuardNT driver
2. **Assigns** an IP address to the adapter
3. **Sets** MTU to 1420 bytes (optimal for WireGuard over Ethernet)
4. **Configures** the WireGuard tunnel (peer, endpoint, allowed IPs)
5. **Brings up** the adapter
6. **Makes HTTP requests** through the tunnel by binding sockets to the WireGuard interface IP
7. **Demonstrates** split-tunneling (only specified traffic goes through VPN)

## What It DOESN'T Do (Compared to Full wireguard-windows)

❌ No automatic MTU monitoring
❌ No firewall/kill-switch (not needed for split-tunnel)
❌ No dynamic interface watching
❌ No automatic recovery
❌ No boot-time retry logic
❌ No system pitfall detection

**Result:** ~500 lines of code instead of ~3000+

## Requirements

- **Windows 10/11** (x64)
- **.NET 10 SDK**
- **Administrator privileges** (required to create network adapters)
- **WireGuardNT driver** (`wireguard.dll`)
  - Download from: https://www.wireguard.com/install/
  - Or extract from wireguard-windows installation
  - Place `wireguard.dll` in the same directory as the executable

## Getting PIA WireGuard Credentials

1. **Subscribe to Private Internet Access** (https://www.privateinternetaccess.com)

2. **Generate WireGuard Configuration:**
   - Log into PIA account
   - Navigate to WireGuard configuration generator
   - Generate a new configuration
   - Download the `.conf` file

3. **Extract Credentials from Config File:**
   ```ini
   [Interface]
   PrivateKey = YOUR_PRIVATE_KEY_BASE64==
   Address = 10.x.x.x/32          # Your VPN IP
   DNS = 10.0.0.243               # PIA DNS server

   [Peer]
   PublicKey = SERVER_PUBLIC_KEY_BASE64==
   Endpoint = xx.xx.xx.xx:1337    # PIA server IP and port
   AllowedIPs = 0.0.0.0/0, ::/0   # All traffic
   ```

4. **Update Program.cs:**
   Replace the placeholder values:
   ```csharp
   var myPrivateKey = "YOUR_PRIVATE_KEY_BASE64==";
   var piaServerPublicKey = "SERVER_PUBLIC_KEY_BASE64==";
   var piaServerEndpoint = IPAddress.Parse("xx.xx.xx.xx");
   var piaAssignedIP = IPAddress.Parse("10.x.x.x");
   ```

## Building

```bash
cd WireGuardDemo
dotnet build
```

## Running

**Important:** Must run as Administrator!

```powershell
# Run as Administrator
dotnet run
```

Or build and run the executable:

```powershell
dotnet publish -c Release
cd bin/Release/net10.0/publish
# Copy wireguard.dll to this directory
.\WireGuardDemo.exe
```

## Project Structure

```
WireGuardDemo/
├── WireGuardNative.cs      # P/Invoke declarations for wireguard.dll
├── IpHelperNative.cs       # P/Invoke declarations for iphlpapi.dll
├── WireGuardAdapter.cs     # High-level WireGuard adapter manager
├── BoundHttpClient.cs      # HttpClient that binds to specific interface
├── WireGuardConfig.cs      # Configuration utilities and PIA helpers
└── Program.cs              # Demo application
```

## How It Works: Socket Binding for Split-Tunneling

Instead of complex routing rules, this demo uses **socket binding**:

```csharp
// Create HttpClient that binds all connections to WireGuard interface
var httpClient = BoundHttpClient.CreateBoundToInterface(wireGuardIP);

// All requests through this client go through WireGuard
var response = await httpClient.GetAsync("https://www.bing.com");
```

**Under the hood:**
```csharp
var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

// Bind to WireGuard interface IP
socket.Bind(new IPEndPoint(wireGuardIP, 0));

// Now this socket MUST use the WireGuard interface
await socket.ConnectAsync("www.bing.com", 443);
```

**Benefits:**
- ✅ Simple and explicit
- ✅ No complex routing needed
- ✅ No firewall rules needed
- ✅ Perfect control over what goes through VPN

## Using in Your Application

### For HTTPS Traffic:

```csharp
using var adapter = WireGuardAdapter.Create("MyVPN");
adapter.AssignIPAddress(IPAddress.Parse("10.x.x.x"), 32);
adapter.SetMTU(1420);
adapter.SetConfiguration(privateKey, new[] { peerConfig });
adapter.SetState(AdapterState.Up);

// Create HTTP client bound to VPN
var vpnClient = BoundHttpClient.CreateBoundToInterface(IPAddress.Parse("10.x.x.x"));

// All requests through VPN
var response = await vpnClient.GetAsync("https://api.example.com");
```

### For DNS Queries:

```csharp
// Option 1: Use system DNS (set via adapter.SetDNS())
var addresses = await Dns.GetHostAddressesAsync("example.com");

// Option 2: Use a custom DNS client library that supports socket binding
// (e.g., DnsClient.NET with custom UdpClient bound to WireGuard IP)
```

### For Other Protocols:

```csharp
// Create socket bound to WireGuard interface
var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
socket.Bind(new IPEndPoint(wireGuardIP, 0));

// Use socket...
```

## Monitoring and Health

Since you mentioned having external monitoring:

```csharp
// Check if adapter is still up
var state = adapter.GetState();
if (state != AdapterState.Up)
{
    // Alert your monitoring system
}

// Check for connectivity
try
{
    var response = await vpnClient.GetAsync("https://www.bing.com",
        new CancellationTokenSource(TimeSpan.FromSeconds(5)).Token);
}
catch (Exception)
{
    // VPN is down, alert monitoring
}
```

## Troubleshooting

### "wireguard.dll not found"
- Download WireGuard for Windows
- Extract `wireguard.dll` from installation
- Place in same directory as executable

### "Access Denied" when creating adapter
- Run as Administrator
- Check Windows Firewall isn't blocking

### "Failed to assign IP address"
- Check IP isn't already in use
- Ensure adapter was created successfully
- Try a different IP in the 10.x.x.x range

### Traffic not going through tunnel
- Verify socket binding: `socket.LocalEndPoint` should show WireGuard IP
- Check routing table: `route print`
- Verify WireGuard handshake: Use PIA's dashboard or logs

### DNS not working
- `SetDNS()` may fail on older Windows versions (this is OK)
- Use in-app DNS resolution bound to WireGuard interface
- Or manually configure DNS in Network Settings

## Performance Notes

- **MTU 1420**: Optimal for WireGuard to avoid fragmentation
- **Persistent Keepalive 25s**: Keeps NAT mappings alive, prevents timeouts
- **Socket Binding**: Zero routing overhead, direct interface selection

## Security Notes

⚠️ **This demo does NOT include:**
- DNS leak protection (use socket-bound DNS or trust your DNS config)
- Kill-switch (traffic can leak if not bound to WireGuard interface)
- IPv6 leak protection

For production VPN clients, implement firewall rules as shown in the full wireguard-windows implementation.

## License

This demo code is provided as-is for educational purposes.

WireGuard® is a registered trademark of Jason A. Donenfeld.
