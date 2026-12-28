using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>
/// Periodically refreshes the file-based phone number blacklist by loading
/// the embedded blacklist resource and all matching files from the configured
/// directory, then publishes the resulting snapshot to the provider.
/// </summary>
/// <remarks>
/// The existing snapshot remains active if a refresh fails. The initial
/// refresh must succeed before the hosted service starts its refresh loop.
/// </remarks>
public sealed class FilePhoneNumberBlacklistRefreshService : BackgroundService
{
    private const string ResourceName = "Indice.Features.Identity.Core.PhoneNumberValidation.Resources.phones-blacklist.conf";

    private readonly PhoneNumberBlacklistOptions _options;
    private readonly string? _directoryPath = null;
    private readonly FilePhoneNumberBlacklistProvider _provider;
    private readonly ILogger<FilePhoneNumberBlacklistRefreshService> _logger;

    /// <summary>
    /// The constructor of the BackgroundService implementation.
    /// </summary>
    /// <param name="options"></param>
    /// <param name="provider"></param>
    /// <param name="logger"></param>
    public FilePhoneNumberBlacklistRefreshService(
        IOptions<PhoneNumberBlacklistOptions> options,
        FilePhoneNumberBlacklistProvider provider,
        ILogger<FilePhoneNumberBlacklistRefreshService> logger) {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        if (!string.IsNullOrWhiteSpace(_options.Directory)) {
            _directoryPath = Path.GetFullPath(_options.Directory);
        }
        _provider = provider;
        _logger = logger;
    }

    /// <summary>
    /// Loads the initial blacklist before the hosted service starts.
    /// </summary>
    public override async Task StartAsync(CancellationToken cancellationToken) {
        try {
            await RefreshAsync(cancellationToken);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            throw;
        } catch (Exception ex) {
            _logger.LogCritical(ex, "Failed to initialize the file-based phone number blacklist.");
            throw;
        }

        await base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        if (_directoryPath is null) {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.RefreshSeconds));

        try {
            while (await timer.WaitForNextTickAsync(stoppingToken)) {
                try {
                    await RefreshAsync(stoppingToken);
                } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
                    break;
                } catch (Exception ex) {
                    _logger.LogError(ex, "Failed to refresh the phone number blacklist.");
                }
            }
        } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            _logger.LogDebug("Phone number blacklist refresh loop canceled.");
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken) {
        var blacklist = new HashSet<string>(StringComparer.Ordinal);
        var invalidEntries = 0;
        var fileCount = 0;

        var assembly = typeof(FilePhoneNumberBlacklistProvider).Assembly;

        using (var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource not found: {ResourceName}"))
        using (var reader = new StreamReader(stream)) {
            invalidEntries += await LoadEntriesAsync(
                reader,
                blacklist,
                cancellationToken);
        }

        // Include all configured external blacklist files.
        if (_directoryPath is not null) {
            if (!Directory.Exists(_directoryPath)) {
                throw new DirectoryNotFoundException(
                    $"Phone number blacklist directory not found: {_directoryPath}");
            }

            foreach (var filePath in Directory.EnumerateFiles(
                         _directoryPath,
                         _options.SearchPattern,
                         SearchOption.TopDirectoryOnly)) {
                cancellationToken.ThrowIfCancellationRequested();

                fileCount++;

                invalidEntries += await LoadFileAsync(
                    filePath,
                    blacklist,
                    cancellationToken);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        _provider.Update(blacklist);

        _logger.LogInformation(
            "Phone number blacklist refreshed. " +
            "External files: {FileCount}, Unique entries: {EntryCount}, Invalid entries: {InvalidCount}.",
            fileCount,
            blacklist.Count,
            invalidEntries);
    }

    private static async Task<int> LoadFileAsync(
        string filePath,
        HashSet<string> blacklist,
        CancellationToken cancellationToken) {
        using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 64 * 1024,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        using var reader = new StreamReader(stream);

        return await LoadEntriesAsync(reader, blacklist, cancellationToken);
    }

    private static async Task<int> LoadEntriesAsync(
        TextReader reader,
        HashSet<string> blacklist,
        CancellationToken cancellationToken) {
        var invalidEntries = 0;

        while (await reader.ReadLineAsync(cancellationToken) is { } line) {
            var value = line.Trim();

            if (value.Length == 0) {
                continue;
            }

            var normalized = FilePhoneNumberBlacklistProvider.Normalize(value);

            if (normalized is null) {
                invalidEntries++;
                continue;
            }

            blacklist.Add(normalized);
        }

        return invalidEntries;
    }
}
