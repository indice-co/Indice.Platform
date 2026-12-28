namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>
/// Combines multiple phone number blacklist sources into a single provider.
/// A phone number is considered blacklisted if any underlying provider
/// identifies it as blacklisted.
/// </summary>
/// <param name="configurationProvider">
/// The provider that checks phone numbers configured through application settings.
/// </param>
/// <param name="fileProvider">
/// The provider that checks phone numbers loaded from the embedded resource
/// and configured local or Azure Blob Storage files.
/// </param>
public sealed class CompositePhoneNumberBlacklistProvider(
    ConfigurationPhoneNumberBlacklistProvider configurationProvider,
    FilePhoneNumberBlacklistProvider fileProvider)
    : IPhoneNumberBlacklistProvider
{
    /// <inheritdoc />
    public bool IsPhoneNumberBlacklisted(string phoneNumber) =>
        configurationProvider.IsPhoneNumberBlacklisted(phoneNumber) ||
        fileProvider.IsPhoneNumberBlacklisted(phoneNumber);
}
