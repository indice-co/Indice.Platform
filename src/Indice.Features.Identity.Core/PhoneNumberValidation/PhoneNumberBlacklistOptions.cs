using Indice.Features.Identity.Core.Blacklists;

namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>Provides configuration options for phone number blacklist validation.</summary>
public sealed class PhoneNumberBlacklistOptions
{
    /// <summary>The configuration section name used to bind these options.</summary>
    public const string SectionName = "PhoneNumberBlacklist";

    /// <summary>Gets or sets whether phone number blacklist validation is enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets a comma-separated list of additional phone numbers to blacklist.</summary>
    public string? Numbers { get; set; }

    /// <summary>Gets or sets the directory containing phone number blacklist files.</summary>
    public string? Directory { get; set; } = string.Empty;

    /// <summary>Gets or sets the search pattern used to identify local blacklist files.</summary>
    public string SearchPattern { get; set; } = "*.txt";

    /// <summary>Gets or sets the interval, in seconds, between blacklist refreshes.</summary>
    public int RefreshSeconds { get; set; } = 3600;

    /// <summary>Gets or sets the optional Azure Blob Storage source.</summary>
    public BlacklistBlobStorageOptions? BlobStorage { get; set; }
}
