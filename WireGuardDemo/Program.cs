using System.Net;
using WireGuardDemo;
using static WireGuardDemo.WireGuardConfig;

Console.WriteLine("=== WireGuard .NET 10 Demo ===");
Console.WriteLine();

// NOTE: This demo shows the minimal setup for a WireGuard tunnel
// You need to replace the placeholder values with your actual PIA credentials

try
{
    // Step 1: Generate or load your WireGuard private key
    Console.WriteLine("Step 1: Key Generation");
    Console.WriteLine("In production, you would:");
    Console.WriteLine("  1. Generate a private key: wg genkey");
    Console.WriteLine("  2. Derive public key: wg pubkey");
    Console.WriteLine("  3. Register the public key with PIA");
    Console.WriteLine("  4. Get your assigned VPN IP from PIA");
    Console.WriteLine();

    // For this demo, we'll use placeholder keys
    // REPLACE THESE WITH YOUR ACTUAL PIA CREDENTIALS
    var myPrivateKey = "REPLACE_WITH_YOUR_BASE64_PRIVATE_KEY";
    var piaServerPublicKey = "REPLACE_WITH_PIA_SERVER_PUBLIC_KEY";
    var piaServerEndpoint = IPAddress.Parse("1.2.3.4"); // Replace with actual PIA server IP
    var piaAssignedIP = IPAddress.Parse("10.0.0.2"); // Replace with IP assigned by PIA
    var piaDnsServer = IPAddress.Parse("10.0.0.243"); // PIA's DNS server

    Console.WriteLine("Configuration:");
    Console.WriteLine($"  Your Private Key: {myPrivateKey.Substring(0, 10)}...");
    Console.WriteLine($"  PIA Server Public Key: {piaServerPublicKey.Substring(0, 10)}...");
    Console.WriteLine($"  PIA Server Endpoint: {piaServerEndpoint}:1337");
    Console.WriteLine($"  Your VPN IP: {piaAssignedIP}");
    Console.WriteLine($"  PIA DNS: {piaDnsServer}");
    Console.WriteLine();

    // Check if we're using placeholders
    if (myPrivateKey.StartsWith("REPLACE"))
    {
        Console.WriteLine("⚠️  WARNING: Using placeholder configuration!");
        Console.WriteLine("⚠️  This demo will create the adapter but won't actually connect.");
        Console.WriteLine("⚠️  Replace the placeholder values with real PIA credentials.");
        Console.WriteLine();
        Console.WriteLine("To get real PIA WireGuard credentials:");
        Console.WriteLine("  1. Subscribe to Private Internet Access");
        Console.WriteLine("  2. Generate WireGuard keys in PIA's control panel");
        Console.WriteLine("  3. Download the WireGuard configuration file");
        Console.WriteLine("  4. Extract the keys and IPs from the config");
        Console.WriteLine();
    }

    // Step 2: Create WireGuard adapter
    Console.WriteLine("Step 2: Creating WireGuard Adapter");
    using var adapter = WireGuardAdapter.Create("PIA_Demo");
    Console.WriteLine();

    // Step 3: Assign IP address to the adapter
    Console.WriteLine("Step 3: Assigning IP Address");
    adapter.AssignIPAddress(piaAssignedIP, 32); // /32 for point-to-point
    Console.WriteLine();

    // Step 4: Set MTU (typical for WireGuard over Ethernet)
    Console.WriteLine("Step 4: Setting MTU");
    adapter.SetMTU(1420); // 1500 (Ethernet) - 80 (WireGuard overhead)
    Console.WriteLine();

    // Step 5: Configure the WireGuard tunnel
    Console.WriteLine("Step 5: Configuring WireGuard Tunnel");

    if (!myPrivateKey.StartsWith("REPLACE"))
    {
        var peerConfig = new WireGuardPeerConfig
        {
            PublicKey = DecodeKey(piaServerPublicKey),
            Endpoint = WireGuardNative.SockAddrInet.FromIPv4(piaServerEndpoint, 1337),
            PersistentKeepalive = 25, // Keep NAT alive
            AllowedIPs = new[]
            {
                // For split-tunnel (HTTPS/DNS only), you could specify just the IPs you need
                // For full tunnel, use 0.0.0.0/0
                WireGuardNative.WireGuardAllowedIP.FromIPv4(IPAddress.Parse("0.0.0.0"), 0),
            }
        };

        adapter.SetConfiguration(
            DecodeKey(myPrivateKey),
            new[] { peerConfig });
    }
    else
    {
        Console.WriteLine("⚠️  Skipping WireGuard configuration (using placeholder keys)");
    }
    Console.WriteLine();

    // Step 6: Bring the adapter up
    Console.WriteLine("Step 6: Bringing Adapter Up");
    adapter.SetState(WireGuardNative.AdapterState.Up);
    Console.WriteLine();

    // Optional: Set DNS (may fail on some Windows versions, that's OK)
    Console.WriteLine("Step 7: Setting DNS (optional)");
    adapter.SetDNS(piaDnsServer);
    Console.WriteLine();

    if (!myPrivateKey.StartsWith("REPLACE"))
    {
        // Step 8: Test connectivity by making an HTTP request
        Console.WriteLine("Step 8: Testing Connectivity");
        Console.WriteLine("Creating HTTP client bound to WireGuard interface...");

        using var httpClient = BoundHttpClient.CreateBoundToInterface(piaAssignedIP);

        Console.WriteLine("Making request to https://www.bing.com...");
        try
        {
            var response = await httpClient.GetAsync("https://www.bing.com");
            Console.WriteLine($"Response: {response.StatusCode}");

            var html = await response.Content.ReadAsStringAsync();
            Console.WriteLine($"Response length: {html.Length} bytes");
            Console.WriteLine($"Response preview: {html.Substring(0, Math.Min(200, html.Length))}...");
            Console.WriteLine();
            Console.WriteLine("✅ SUCCESS! Traffic routed through WireGuard tunnel!");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Request failed: {ex.Message}");
        }
        Console.WriteLine();

        // Step 9: Check your public IP
        Console.WriteLine("Step 9: Checking Public IP");
        try
        {
            var ipResponse = await httpClient.GetStringAsync("https://api.ipify.org");
            Console.WriteLine($"Your public IP (via WireGuard): {ipResponse}");
            Console.WriteLine("(This should be a PIA exit node IP)");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to check public IP: {ex.Message}");
        }
        Console.WriteLine();
    }
    else
    {
        Console.WriteLine("Step 8-9: Skipped (placeholder configuration)");
        Console.WriteLine();
    }

    // Step 10: How to use in your application
    Console.WriteLine("Step 10: Using in Your Application");
    Console.WriteLine("To route specific traffic through the tunnel:");
    Console.WriteLine();
    Console.WriteLine("  // Create HttpClient bound to WireGuard");
    Console.WriteLine($"  var client = BoundHttpClient.CreateBoundToInterface(IPAddress.Parse(\"{piaAssignedIP}\"));");
    Console.WriteLine();
    Console.WriteLine("  // All requests will go through WireGuard");
    Console.WriteLine("  var response = await client.GetAsync(\"https://example.com\");");
    Console.WriteLine();
    Console.WriteLine("For DNS queries, bind your DNS client to the WireGuard interface IP.");
    Console.WriteLine("Other traffic on your system will use normal routing.");
    Console.WriteLine();

    Console.WriteLine("Press Enter to shut down the adapter...");
    Console.ReadLine();

    Console.WriteLine("Cleaning up...");
}
catch (Exception ex)
{
    Console.WriteLine($"❌ Error: {ex.Message}");
    Console.WriteLine($"Stack trace: {ex.StackTrace}");
    return 1;
}

Console.WriteLine();
Console.WriteLine("✅ Demo completed successfully!");
return 0;
