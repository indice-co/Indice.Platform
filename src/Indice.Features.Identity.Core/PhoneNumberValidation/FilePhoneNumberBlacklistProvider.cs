using System.Collections.Frozen;
using Indice.Globalization;

namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>Provides phone numbers from the embedded blacklist and configured local or blob text files.</summary>
public sealed class FilePhoneNumberBlacklistProvider : IPhoneNumberBlacklistProvider
{
    private FrozenSet<string> _blacklist = new HashSet<string>(StringComparer.Ordinal).ToFrozenSet(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool IsPhoneNumberBlacklisted(string phoneNumber) {
        var normalized = Normalize(phoneNumber);
        return normalized is not null && Volatile.Read(ref _blacklist).Contains(normalized);
    }

    internal void Update(HashSet<string> blacklist) {
        ArgumentNullException.ThrowIfNull(blacklist);
        Volatile.Write(ref _blacklist, blacklist.ToFrozenSet(StringComparer.Ordinal));
    }

    internal static string? Normalize(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
            PhoneNumber.TryParse(value.Trim(), out var normalized)
                ? normalized.ToString("O")
                : null;
}
