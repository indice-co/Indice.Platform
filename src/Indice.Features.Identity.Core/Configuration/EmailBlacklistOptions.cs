using Indice.Features.Identity.Core.Blacklists;

namespace Indice.Features.Identity.Core.Configuration;

/// <summary>Options for configuring email domain blacklist validation and sources.</summary>
public class EmailBlacklistOptions
{
    /// <summary>The name of the configuration section.</summary>
    public const string Name = "EmailBlacklist";

    /// <summary>Indicates whether the domain blacklist is enabled.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Comma-separated domains to be blacklisted.</summary>
    public string? Domains { get; set; }

    /// <summary>Gets or sets the directory containing additional domain blacklist text files.</summary>
    public string? Directory { get; set; }

    /// <summary>Gets or sets the search pattern for local domain blacklist files.</summary>
    public string SearchPattern { get; set; } = "*.txt";

    /// <summary>Gets or sets the interval, in seconds, between source refreshes.</summary>
    public int RefreshSeconds { get; set; } = 3600;

    /// <summary>Gets or sets the optional Azure Blob Storage source.</summary>
    public BlacklistBlobStorageOptions? BlobStorage { get; set; }
}
