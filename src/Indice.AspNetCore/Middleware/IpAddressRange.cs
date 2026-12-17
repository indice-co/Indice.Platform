using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Indice.AspNetCore.Middleware;

/// <summary>Represents an IP address or CIDR network used for IP matching.</summary>
internal sealed class IpAddressRange : IEquatable<IpAddressRange>
{
    private readonly byte[] _networkAddressBytes;

    private IpAddressRange(byte[] networkAddressBytes, int prefixLength) {
        _networkAddressBytes = networkAddressBytes;
        PrefixLength = prefixLength;
        NetworkAddress = new IPAddress(networkAddressBytes);
    }

    /// <summary>The network address. For a CIDR range, this is the first address in the range.</summary>
    public IPAddress NetworkAddress { get; }

    /// <summary>The network prefix length.</summary>
    public int PrefixLength { get; }

    /// <summary>Parses an IP address or CIDR range.</summary>
    /// <exception cref="FormatException">The value is not a valid IP address or CIDR range.</exception>
    public static IpAddressRange Parse(string value) {
        if (!TryParse(value, out var range)) {
            throw new FormatException($"'{value}' is not a valid IP address or CIDR range.");
        }
        return range!;
    }

    /// <summary>Attempts to parse an IP address or CIDR range.</summary>
    public static bool TryParse(string? value, out IpAddressRange? range) {
        range = null;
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

        var addressBytes = address.GetAddressBytes();
        var maximumPrefixLength = addressBytes.Length * 8;
        var prefixLength = maximumPrefixLength;
        if (separatorIndex >= 0 &&
            (!int.TryParse(value[(separatorIndex + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out prefixLength) ||
             prefixLength < 0 || prefixLength > maximumPrefixLength)) {
            return false;
        }

        var networkAddressBytes = addressBytes.ToArray();
        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;

        if (remainingBits > 0) {
            networkAddressBytes[fullBytes] &= (byte)(0xFF << (8 - remainingBits));
            fullBytes++;
        }

        Array.Clear(networkAddressBytes, fullBytes, networkAddressBytes.Length - fullBytes);
        range = new IpAddressRange(networkAddressBytes, prefixLength);
        return true;
    }

    /// <summary>Determines whether an address belongs to any of the supplied IP addresses or CIDR ranges.</summary>
    public static bool ContainsAny(IpAddressRange[] ranges, IPAddress? address) {
        if (address is null) {
            return false;
        }

        var addressBytes = address.GetAddressBytes();
        // RemoteIpAddress can be IPv4-mapped IPv6 when the server socket is dual-mode.
        var alternativeAddressBytes = address.IsIPv4MappedToIPv6
            ? address.MapToIPv4().GetAddressBytes()
            : address.AddressFamily == AddressFamily.InterNetwork
                ? address.MapToIPv6().GetAddressBytes()
                : null;

        foreach (var range in ranges) {
            if (range.Matches(addressBytes) ||
                (alternativeAddressBytes is not null && range.Matches(alternativeAddressBytes))) {
                return true;
            }
        }
        return false;
    }

    private bool Matches(byte[] addressBytes) {
        if (addressBytes.Length != _networkAddressBytes.Length) {
            return false;
        }

        var fullBytes = PrefixLength / 8;
        for (var i = 0; i < fullBytes; i++) {
            if (addressBytes[i] != _networkAddressBytes[i]) {
                return false;
            }
        }

        var remainingBits = PrefixLength % 8;
        if (remainingBits == 0) {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (addressBytes[fullBytes] & mask) == _networkAddressBytes[fullBytes];
    }

    public bool Equals(IpAddressRange? other) =>
        other is not null &&
        PrefixLength == other.PrefixLength &&
        _networkAddressBytes.SequenceEqual(other._networkAddressBytes);

    public override bool Equals(object? obj) => obj is IpAddressRange other && Equals(other);

    public override int GetHashCode() {
        var hash = new HashCode();
        hash.Add(PrefixLength);
        foreach (var addressByte in _networkAddressBytes) {
            hash.Add(addressByte);
        }
        return hash.ToHashCode();
    }
}
