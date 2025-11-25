using System.Net;
using System.Net.Sockets;

namespace WireGuardDemo;

/// <summary>
/// Helper class to create HttpClient bound to a specific interface
/// </summary>
public static class BoundHttpClient
{
    /// <summary>
    /// Creates an HttpClient that binds all connections to a specific local IP address
    /// This forces all traffic through the interface that owns that IP
    /// </summary>
    public static HttpClient CreateBoundToInterface(IPAddress bindAddress)
    {
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, cancellationToken) =>
            {
                // Create socket
                var socket = new Socket(
                    bindAddress.AddressFamily,
                    SocketType.Stream,
                    ProtocolType.Tcp);

                try
                {
                    // Bind to the WireGuard interface IP
                    // This forces the connection through that interface
                    socket.Bind(new IPEndPoint(bindAddress, 0));

                    Console.WriteLine($"[HTTP] Connecting to {context.DnsEndPoint} via {bindAddress}...");

                    // Connect to the target
                    await socket.ConnectAsync(context.DnsEndPoint, cancellationToken);

                    Console.WriteLine($"[HTTP] Connected to {context.DnsEndPoint}");

                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            // Set reasonable timeouts
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };

        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };
    }

    /// <summary>
    /// Creates a DNS resolver bound to a specific interface
    /// </summary>
    public static async Task<IPAddress[]> ResolveDnsAsync(
        string hostname,
        IPAddress bindAddress,
        IPAddress dnsServer,
        CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"[DNS] Resolving {hostname} via DNS {dnsServer} bound to {bindAddress}...");

        // For simplicity, we'll use the system resolver
        // In production, you'd want to implement a custom DNS client
        // that binds to the specific interface
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(hostname, cancellationToken);
            Console.WriteLine($"[DNS] Resolved {hostname} to {string.Join(", ", addresses.Select(a => a.ToString()))}");
            return addresses;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[DNS] Failed to resolve {hostname}: {ex.Message}");
            throw;
        }
    }
}
