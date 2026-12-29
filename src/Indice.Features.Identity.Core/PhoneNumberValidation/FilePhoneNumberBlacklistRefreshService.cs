using Indice.Features.Identity.Core.Blacklists;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Identity.Core.PhoneNumberValidation;

/// <summary>Refreshes the embedded and external phone number blacklist sources into one snapshot.</summary>
public sealed class FilePhoneNumberBlacklistRefreshService : BackgroundService
{
    private const string ResourceName = "Indice.Features.Identity.Core.PhoneNumberValidation.Resources.phones-blacklist.conf";

    private readonly PhoneNumberBlacklistOptions _options;
    private readonly FilePhoneNumberBlacklistProvider _provider;
    private readonly IBlacklistTextFileSource _textFileSource;
    private readonly ILogger<FilePhoneNumberBlacklistRefreshService> _logger;

    /// <summary>Creates a refresh service that supports local files and the embedded resource.</summary>
    public FilePhoneNumberBlacklistRefreshService(
        IOptions<PhoneNumberBlacklistOptions> options,
        FilePhoneNumberBlacklistProvider provider,
        ILogger<FilePhoneNumberBlacklistRefreshService> logger)
        : this(options, provider, logger, new BlacklistTextFileSource(null)) { }

    /// <summary>Creates a refresh service using the configured shared text source.</summary>
    public FilePhoneNumberBlacklistRefreshService(
        IOptions<PhoneNumberBlacklistOptions> options,
        FilePhoneNumberBlacklistProvider provider,
        ILogger<FilePhoneNumberBlacklistRefreshService> logger,
        IBlacklistTextFileSource textFileSource) {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _textFileSource = textFileSource ?? throw new ArgumentNullException(nameof(textFileSource));
    }

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken) {
        try {
            await RefreshAsync(cancellationToken);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            throw;
        } catch (Exception ex) {
            _logger.LogCritical(ex, "Failed to initialize the phone number blacklist.");
            throw;
        }
        await base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        if (string.IsNullOrWhiteSpace(_options.Directory) && _options.BlobStorage is null) {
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
                    _logger.LogError(ex, "Failed to refresh the phone number blacklist; the previous snapshot remains active.");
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
            ?? throw new InvalidOperationException($"Embedded resource not found: {ResourceName}"))
        using (var reader = new StreamReader(stream)) {
            invalidEntries += await BlacklistTextLoader.AddEntriesAsync(
                reader, blacklist, FilePhoneNumberBlacklistProvider.Normalize, supportsComments: true, cancellationToken);
        }

        await foreach (var file in _textFileSource.ReadAsync(
                           _options.Directory,
                           _options.SearchPattern,
                           _options.BlobStorage,
                           cancellationToken).WithCancellation(cancellationToken)) {
            using var reader = new StreamReader(file.Content);
            fileCount++;
            invalidEntries += await BlacklistTextLoader.AddEntriesAsync(
                reader, blacklist, FilePhoneNumberBlacklistProvider.Normalize, supportsComments: true, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _provider.Update(blacklist);
        _logger.LogInformation(
            "Phone number blacklist refreshed. External files: {FileCount}, unique entries: {EntryCount}, invalid entries: {InvalidCount}.",
            fileCount,
            blacklist.Count,
            invalidEntries);
    }
}
