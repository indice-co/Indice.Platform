using Indice.Features.Identity.Core.Blacklists;

namespace Indice.Features.Identity.Core.PasswordValidation;

/// <summary>Options for local-file and Azure Blob Storage password blacklist sources.</summary>
public sealed class PasswordBlacklistOptions
{
    /// <summary>The configuration section used for external password blacklist sources.</summary>
    public const string SectionName = "PasswordBlacklist";

    /// <summary>Gets or sets the directory containing additional password blacklist files.</summary>
    public string? Directory { get; set; }

    /// <summary>Gets or sets the search pattern for local password blacklist files.</summary>
    public string SearchPattern { get; set; } = "*.txt";

    /// <summary>Gets or sets the interval, in seconds, between source refreshes.</summary>
    public int RefreshSeconds { get; set; } = 3600;

    /// <summary>Gets or sets the optional Azure Blob Storage source.</summary>
    public BlacklistBlobStorageOptions? BlobStorage { get; set; }
}
