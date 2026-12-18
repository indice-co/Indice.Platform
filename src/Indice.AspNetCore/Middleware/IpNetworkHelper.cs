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

        // Preserve IPv6 ScopeId during network normalization.
        if (value.Contains('%')) {
            return TryParseAndNormalize(value, out network);
        }

#if NET10_0_OR_GREATER
        return IPNetwork.TryParse(value, out network);
#else
        // .NET 8/9 compatibility: normalize CIDR inputs rejected by IPNetwork.TryParse.
        return IPNetwork.TryParse(value, out network) || TryParseAndNormalize(value, out network);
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

            if (mappedAddress is null) {
                if (address.AddressFamily == AddressFamily.InterNetwork) {
                    mappedAddress = address.MapToIPv6();
                }
#if NET8_0
                else if (address.IsIPv4MappedToIPv6) {
                    // .NET 8 requires explicit IPv4 conversion for matching.
                    mappedAddress = address.MapToIPv4();
                }
#endif
            }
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
