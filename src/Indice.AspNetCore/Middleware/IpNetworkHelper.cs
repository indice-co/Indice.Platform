using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Indice.AspNetCore.Middleware;

/// <summary>Parsing and compatibility helpers for <see cref="IPNetwork"/> values.</summary>
internal static class IpNetworkHelper
{
    /// <summary>Parses an IP address or CIDR network.</summary>
    /// <exception cref="FormatException">The value is not a valid IP address or CIDR network.</exception>
    public static IPNetwork Parse(string value) {
        if (!TryParse(value, out var network)) {
            throw new FormatException($"'{value}' is not a valid IP address or CIDR network.");
        }
        return network;
    }

    /// <summary>Attempts to parse an IP address or CIDR network.</summary>
    public static bool TryParse(string? value, out IPNetwork network) {
        network = default;
        if (string.IsNullOrWhiteSpace(value)) {
            return false;
        }

        value = value.Trim();
        var separatorIndex = value.IndexOf('/');
        if (separatorIndex >= 0 && value.IndexOf('/', separatorIndex + 1) >= 0) {
            return false;
        }

        var addressText = (separatorIndex >= 0 ? value[..separatorIndex] : value).Trim();
        if (!IPAddress.TryParse(addressText, out var address)) {
            return false;
        }

        var prefixLength = address!.AddressFamily == AddressFamily.InterNetwork ? 32 : 128;
        if (separatorIndex >= 0 &&
            (!int.TryParse(value[(separatorIndex + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out prefixLength) ||
             prefixLength < 0 || prefixLength > (address.AddressFamily == AddressFamily.InterNetwork ? 32 : 128))) {
            return false;
        }

        // IPNetwork requires all host bits to be zero in its base address on every
        // supported target framework (.NET 8+). Normalize before constructing it,
        // preserving the scope ID for scoped IPv6 networks.
        var networkAddress = NormalizeAddress(address, prefixLength);
        network = new IPNetwork(networkAddress, prefixLength);
        return true;
    }

    /// <summary>Determines whether an address belongs to any of the supplied networks.</summary>
    public static bool ContainsAny(IPNetwork[] networks, IPAddress? address) {
        if (address is null) {
            return false;
        }

        foreach (var network in networks) {
            if (network.BaseAddress.AddressFamily == AddressFamily.InterNetwork) {
                // IPNetwork.Contains requires matching address families. Normalize mapped
                // IPv6 client addresses to IPv4 before checking an IPv4 network.
                var ipv4Address = address.IsIPv4MappedToIPv6
                    ? address.MapToIPv4()
                    : address;

                if (ipv4Address.AddressFamily == AddressFamily.InterNetwork && network.Contains(ipv4Address)) {
                    return true;
                }
                continue;
            }

            var ipv6Address = address.AddressFamily == AddressFamily.InterNetwork
                ? address.MapToIPv6()
                : address;

            if (ipv6Address.IsIPv4MappedToIPv6) {
                // IPNetwork.Contains requires matching address families. Compare mapped
                // addresses by their IPv6 bytes to preserve cross-family matching.
                if (ContainsMappedIpv6Address(network, ipv6Address)) {
                    return true;
                }
            } else if (network.Contains(ipv6Address)) {
                return true;
            }
        }

        return false;
    }

    private static IPAddress NormalizeAddress(IPAddress address, int prefixLength) {
        var bytes = address.GetAddressBytes();
        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;

        if (remainingBits > 0) {
            bytes[fullBytes] &= (byte)(0xFF << (8 - remainingBits));
            fullBytes++;
        }

        Array.Clear(bytes, fullBytes, bytes.Length - fullBytes);
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? new IPAddress(bytes, address.ScopeId)
            : new IPAddress(bytes);
    }

    private static bool ContainsMappedIpv6Address(IPNetwork network, IPAddress address) {
        var networkBytes = network.BaseAddress.GetAddressBytes();
        var addressBytes = address.GetAddressBytes();
        var fullBytes = network.PrefixLength / 8;

        for (var i = 0; i < fullBytes; i++) {
            if (networkBytes[i] != addressBytes[i]) {
                return false;
            }
        }

        var remainingBits = network.PrefixLength % 8;
        if (remainingBits == 0) {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (networkBytes[fullBytes] & mask) == (addressBytes[fullBytes] & mask);
    }
}
