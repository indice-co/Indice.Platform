namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>
/// Provides configuration options for phone number blacklist validation.
/// </summary>
public sealed class PhoneNumberBlacklistOptions
{
    /// <summary>
    /// The configuration section name used to bind these options.
    /// </summary>
    public const string SectionName = "PhoneNumberBlacklist";

    /// <summary>
    /// Gets or sets a value indicating whether phone number blacklist validation is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a comma-separated list of additional phone numbers to blacklist.
    /// </summary>
    public string? Numbers { get; set; }

    /// <summary>
    /// Gets or sets the directory containing phone number blacklist files.
    /// When <see langword="null"/> or empty, only the embedded blacklist is used.
    /// </summary>
    public string? DirectoryPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the search pattern used to identify blacklist files in the configured directory.
    /// </summary>
    public string SearchPattern { get; set; } = "*.txt";

    /// <summary>
    /// Gets or sets the interval, in seconds, between blacklist refreshes.
    /// Defaults to 3600 seconds (one hour).
    /// </summary>
    public int RefreshSeconds { get; set; } = 3600;
}
