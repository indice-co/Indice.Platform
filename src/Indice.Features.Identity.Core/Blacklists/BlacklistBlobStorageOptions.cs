namespace Indice.Features.Identity.Core.Blacklists;

/// <summary>Azure Blob Storage source settings shared by identity blacklists.</summary>
public sealed class BlacklistBlobStorageOptions
{
    /// <summary>The named Azure storage connection used by identity blacklist readers.</summary>
    public const string ConnectionName = "StorageConnection";

    /// <summary>Gets or sets the existing blob container name.</summary>
    public string? ContainerName { get; set; }

    /// <summary>Gets or sets the prefix under which blacklist text blobs are stored.</summary>
    public string? Prefix { get; set; }
}
