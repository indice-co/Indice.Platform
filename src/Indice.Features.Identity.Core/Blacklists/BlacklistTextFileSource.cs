using System.Runtime.CompilerServices;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Indice.Services;

namespace Indice.Features.Identity.Core.Blacklists;

/// <summary>A text stream returned by a configured blacklist source.</summary>
public sealed record BlacklistTextFile(string Name, Stream Content) : IDisposable, IAsyncDisposable
{
    public void Dispose() => Content.Dispose();

    public ValueTask DisposeAsync() => Content.DisposeAsync();
}

/// <summary>Reads configured local files and blob files for blacklist snapshot refreshes.</summary>
public interface IBlacklistTextFileSource
{
    IAsyncEnumerable<BlacklistTextFile> ReadAsync(
        string? directory,
        string searchPattern,
        BlacklistBlobStorageOptions? blobStorage,
        CancellationToken cancellationToken);
}

/// <summary>Reads configured local files and text blobs without creating blob containers.</summary>
internal sealed class BlacklistTextFileSource : IBlacklistTextFileSource
{
    private readonly Lazy<BlobServiceClient>? _blobServiceClient;
    private readonly Dictionary<string, BlobContainerClient> _containers = new(StringComparer.Ordinal);
    private readonly object _containerLock = new();

    public BlacklistTextFileSource(AzureClientFactory? azureClientFactory) {
        _blobServiceClient = azureClientFactory is null
            ? null
            : new Lazy<BlobServiceClient>(
                () => azureClientFactory.CreateBlobServiceClient(BlacklistBlobStorageOptions.ConnectionName),
                LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async IAsyncEnumerable<BlacklistTextFile> ReadAsync(
        string? directory,
        string searchPattern,
        BlacklistBlobStorageOptions? blobStorage,
        [EnumeratorCancellation] CancellationToken cancellationToken) {
        if (!string.IsNullOrWhiteSpace(directory)) {
            var fullPath = Path.GetFullPath(directory);
            if (!Directory.Exists(fullPath)) {
                throw new DirectoryNotFoundException($"Blacklist directory not found: {fullPath}");
            }

            foreach (var filePath in Directory.EnumerateFiles(fullPath, searchPattern, SearchOption.TopDirectoryOnly)) {
                cancellationToken.ThrowIfCancellationRequested();
                await using var fileStream = new FileStream(
                    filePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read | FileShare.Delete,
                    bufferSize: 64 * 1024,
                    options: FileOptions.Asynchronous | FileOptions.SequentialScan);
                var stream = new MemoryStream();
                await fileStream.CopyToAsync(stream, cancellationToken);
                stream.Position = 0;
                yield return new BlacklistTextFile(Path.GetFileName(filePath), stream);
            }
        }

        if (blobStorage is null) {
            yield break;
        }

        if (_blobServiceClient is null) {
            throw new InvalidOperationException("Azure Blob Storage source is not registered.");
        }

        if (string.IsNullOrWhiteSpace(blobStorage.ContainerName) || string.IsNullOrWhiteSpace(blobStorage.Prefix)) {
            throw new InvalidOperationException("Blacklist blob storage requires a container name and a prefix.");
        }

        var prefix = blobStorage.Prefix.TrimEnd('/') + "/";
        var container = GetContainer(blobStorage.ContainerName);
        var fileCount = 0;
        await foreach (var blob in container.GetBlobsAsync(
                               traits: BlobTraits.None,
                               states: BlobStates.None,
                               prefix: prefix,
                               cancellationToken: cancellationToken)
                           .WithCancellation(cancellationToken)) {
            cancellationToken.ThrowIfCancellationRequested();
            if (!blob.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) {
                continue;
            }

            var download = await container.GetBlobClient(blob.Name)
                .DownloadStreamingAsync(cancellationToken: cancellationToken);
            fileCount++;
            yield return new BlacklistTextFile(blob.Name, download.Value.Content);
        }

        if (fileCount == 0) {
            throw new FileNotFoundException(
                $"No .txt blacklist blobs were found under prefix '{prefix}' in container '{blobStorage.ContainerName}'.");
        }
    }

    private BlobContainerClient GetContainer(string containerName) {
        lock (_containerLock) {
            if (!_containers.TryGetValue(containerName, out var container)) {
                // GetBlobContainerClient does not create the container. The configured identity only needs read/list access.
                container = _blobServiceClient!.Value.GetBlobContainerClient(containerName);
                _containers.Add(containerName, container);
            }
            return container;
        }
    }
}

internal static class BlacklistTextLoader
{
    public static async Task<int> AddEntriesAsync(
        TextReader reader,
        HashSet<string> entries,
        Func<string, string?> normalize,
        bool supportsComments,
        CancellationToken cancellationToken) {
        var invalidEntries = 0;
        while (await reader.ReadLineAsync(cancellationToken) is { } line) {
            cancellationToken.ThrowIfCancellationRequested();
            if (supportsComments && line.TrimStart().StartsWith('#')) {
                continue;
            }
            if (line.Length == 0 || (supportsComments && string.IsNullOrWhiteSpace(line))) {
                continue;
            }

            var normalized = normalize(line);
            if (normalized is null) {
                invalidEntries++;
                continue;
            }
            entries.Add(normalized);
        }
        return invalidEntries;
    }
}
