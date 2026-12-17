using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Indice.AspNetCore.Middleware;

/// <summary>Compatibility helpers for IP address and network parsing and matching.</summary>
internal static class IpNetworkHelper
{
    public static IPNetwork Parse(string value) =>
        TryParse(value, out var network)
            ? network
            : throw new FormatException($"'{value}' is not a valid IP address or CIDR network.");

    public static bool TryParse(string? value, out IPNetwork network) {
        network = default;
        if (string.IsNullOrWhiteSpace(value)) {
            return false;
        }

        value = value.Trim();
        if (IPAddress.TryParse(value, out var address)) {
            network = new IPNetwork(address!, address!.AddressFamily == AddressFamily.InterNetwork ? 32 : 128);
            return true;
        }

#if NET8_0 || NET9_0
        // .NET 8 and 9 reject CIDR addresses containing host bits. Let IPNetwork handle
        // canonical ranges and normalize only inputs those runtimes cannot parse.
        if (!value.Contains('%') && IPNetwork.TryParse(value, out network)) {
            return true;
        }
        return TryParseAndNormalize(value, out network);
#else
        // Keep scoped IPv6 network addresses on this path so their ScopeId is preserved.
        return value.Contains('%')
            ? TryParseAndNormalize(value, out network)
            : IPNetwork.TryParse(value, out network);
#endif
    }

    public static bool ContainsAny(IPNetwork[] networks, IPAddress? address) {
        if (address is null) {
            return false;
        }

        IPAddress? mappedAddress = null;
        foreach (var network in networks) {
            if (network.Contains(address)) {
                return true;
            }
            if (network.BaseAddress.AddressFamily == address.AddressFamily) {
                continue;
            }

#if NET8_0
            // .NET 8 requires matching address families in IPNetwork.Contains.
            mappedAddress ??= address.AddressFamily == AddressFamily.InterNetwork
                ? address.MapToIPv6()
                : address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : null;
#else
            // .NET 9+ handles IPv4-mapped IPv6 addresses for IPv4 networks itself.
            // The reverse direction still needs an IPv4-to-mapped-IPv6 conversion.
            mappedAddress ??= address.AddressFamily == AddressFamily.InterNetwork
                ? address.MapToIPv6()
                : null;
#endif
            if (mappedAddress is not null && network.Contains(mappedAddress)) {
                return true;
            }
        }
        return false;
    }

    private static bool TryParseAndNormalize(string value, out IPNetwork network) {
        network = default;
        var separatorIndex = value.LastIndexOf('/');
        if (separatorIndex <= 0 ||
            !IPAddress.TryParse(value[..separatorIndex].Trim(), out var address) ||
            !int.TryParse(value.AsSpan(separatorIndex + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var prefixLength) ||
            prefixLength > (address!.AddressFamily == AddressFamily.InterNetwork ? 32 : 128)) {
            return false;
        }

        var bytes = address!.GetAddressBytes();
        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;
        if (remainingBits > 0) {
            bytes[fullBytes++] &= (byte)(0xFF << (8 - remainingBits));
        }
        bytes.AsSpan(fullBytes).Clear();

        var networkAddress = address.AddressFamily == AddressFamily.InterNetworkV6
            ? new IPAddress(bytes, address.ScopeId)
            : new IPAddress(bytes);
        network = new IPNetwork(networkAddress, prefixLength);
        return true;
    }
}
