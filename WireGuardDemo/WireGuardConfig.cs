using System.Net;
using System.Security.Cryptography;

namespace WireGuardDemo;

/// <summary>
/// Utilities for WireGuard configuration
/// </summary>
public static class WireGuardConfig
{
    /// <summary>
    /// Decodes a base64 WireGuard key
    /// </summary>
    public static byte[] DecodeKey(string base64Key)
    {
        var key = Convert.FromBase64String(base64Key);
        if (key.Length != 32)
            throw new ArgumentException("WireGuard keys must be 32 bytes", nameof(base64Key));
        return key;
    }

    /// <summary>
    /// Encodes a WireGuard key to base64
    /// </summary>
    public static string EncodeKey(byte[] key)
    {
        if (key.Length != 32)
            throw new ArgumentException("WireGuard keys must be 32 bytes", nameof(key));
        return Convert.ToBase64String(key);
    }

    /// <summary>
    /// Generates a new WireGuard private key
    /// </summary>
    public static byte[] GeneratePrivateKey()
    {
        var key = new byte[32];
        RandomNumberGenerator.Fill(key);

        // Clamp the key according to Curve25519 spec
        key[0] &= 248;
        key[31] &= 127;
        key[31] |= 64;

        return key;
    }

    /// <summary>
    /// Derives the public key from a private key using Curve25519
    /// Note: This is a placeholder. In production, use a proper Curve25519 library
    /// </summary>
    public static byte[] GetPublicKey(byte[] privateKey)
    {
        // This is a simplified version - in production use a real Curve25519 implementation
        // such as NSec, libsodium-net, or Chaos.NaCl
        throw new NotImplementedException(
            "Public key derivation requires a Curve25519 library. " +
            "For production, use NSec or libsodium-net NuGet package.");
    }

    /// <summary>
    /// Sample configuration builder for Private Internet Access
    /// </summary>
    public static class PIA
    {
        public class ServerConfig
        {
            public required string Name { get; init; }
            public required string Hostname { get; init; }
            public required string PublicKey { get; init; }
            public required IPAddress[] IPs { get; init; }
        }

        // Sample PIA WireGuard servers (you'll need to get actual values from PIA)
        public static readonly ServerConfig[] Servers = new[]
        {
            new ServerConfig
            {
                Name = "US East",
                Hostname = "us-east.privacy.network",
                PublicKey = "REPLACE_WITH_ACTUAL_PIA_PUBLIC_KEY",
                IPs = new[] { IPAddress.Parse("1.2.3.4") } // Replace with actual
            }
        };

        /// <summary>
        /// Creates a WireGuard peer configuration for PIA
        /// </summary>
        public static WireGuardPeerConfig CreatePeerConfig(
            ServerConfig server,
            ushort port = 1337)
        {
            // For PIA, you typically route all traffic (0.0.0.0/0)
            // But since we're doing split-tunnel, we'll configure allowed IPs later
            var allowedIPs = new[]
            {
                // Route all IPv4 traffic through tunnel (for demo)
                WireGuardNative.WireGuardAllowedIP.FromIPv4(IPAddress.Parse("0.0.0.0"), 0),
            };

            return new WireGuardPeerConfig
            {
                PublicKey = DecodeKey(server.PublicKey),
                Endpoint = WireGuardNative.SockAddrInet.FromIPv4(server.IPs[0], port),
                PersistentKeepalive = 25, // Keep NAT mappings alive
                AllowedIPs = allowedIPs
            };
        }
    }
}
