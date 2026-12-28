using Indice.Globalization;

namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>
/// Provides blacklisted phone numbers from the embedded Castle disposable phone number list and optionally from loading additional files.
/// </summary>
public sealed class FilePhoneNumberBlacklistProvider : IPhoneNumberBlacklistProvider
{
    private HashSet<string> _blacklist = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool IsPhoneNumberBlacklisted(string phoneNumber) {
        var normalized = Normalize(phoneNumber);
        return normalized is not null && Volatile.Read(ref _blacklist).Contains(normalized);
    }

    internal void Update(HashSet<string> blacklist) {
        ArgumentNullException.ThrowIfNull(blacklist);
        Volatile.Write(ref _blacklist, blacklist);
    }

    internal static string? Normalize(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
            PhoneNumber.TryParse(value.Trim(), out var normalized)
                ? normalized.ToString("O")
                : null;
}