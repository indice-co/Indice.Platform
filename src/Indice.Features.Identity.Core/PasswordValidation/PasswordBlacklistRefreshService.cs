using Indice.Features.Identity.Core.Blacklists;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Identity.Core.PasswordValidation;

/// <summary>Refreshes external exact-match password blacklist entries into an in-memory snapshot.</summary>
public sealed class PasswordBlacklistRefreshService : BackgroundService
{
    private readonly PasswordBlacklistOptions _options;
    private readonly FilePasswordBlacklistProvider _provider;
    private readonly IBlacklistTextFileSource _textFileSource;
    private readonly ILogger<PasswordBlacklistRefreshService> _logger;

    /// <summary>Creates a password blacklist refresh service.</summary>
    public PasswordBlacklistRefreshService(
        IOptions<PasswordBlacklistOptions> options,
        FilePasswordBlacklistProvider provider,
        IBlacklistTextFileSource textFileSource,
        ILogger<PasswordBlacklistRefreshService> logger) {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _textFileSource = textFileSource ?? throw new ArgumentNullException(nameof(textFileSource));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public override async Task StartAsync(CancellationToken cancellationToken) {
        try {
            await RefreshAsync(cancellationToken);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            throw;
        } catch (IOException ex) {
            _logger.LogCritical("Failed to initialize the password blacklist source. Failure type: {FailureType}.", ex.GetType().Name);
            throw new InvalidOperationException("Failed to initialize the password blacklist source. Check the configured source and storage access.", ex);
        } catch (UnauthorizedAccessException ex) {
            _logger.LogCritical("Failed to initialize the password blacklist source. Failure type: {FailureType}.", ex.GetType().Name);
            throw new InvalidOperationException("Failed to initialize the password blacklist source. Check the configured source and storage access.", ex);
        } catch (InvalidDataException ex) {
            _logger.LogCritical("Failed to initialize the password blacklist source. Failure type: {FailureType}.", ex.GetType().Name);
            throw new InvalidOperationException("Failed to initialize the password blacklist source. Check the configured source and storage access.", ex);
        }
        await base.StartAsync(cancellationToken);
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.RefreshSeconds));
        try {
            while (await timer.WaitForNextTickAsync(stoppingToken)) {
                try {
                    await RefreshAsync(stoppingToken);
                } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
                    break;
                } catch (IOException ex) {
                    _logger.LogError(
                        "Failed to refresh the password blacklist; the previous snapshot remains active. Failure type: {FailureType}.",
                        ex.GetType().Name);
                } catch (UnauthorizedAccessException ex) {
                    _logger.LogError(
                        "Failed to refresh the password blacklist; the previous snapshot remains active. Failure type: {FailureType}.",
                        ex.GetType().Name);
                }
            }
        } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            _logger.LogDebug("Password blacklist refresh service is stopping due to cancellation.");
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken) {
        var blacklist = new HashSet<string>(StringComparer.Ordinal);
        var fileCount = 0;
        await foreach (var file in _textFileSource.ReadAsync(
                           _options.Directory,
                           _options.SearchPattern,
                           _options.BlobStorage,
                           cancellationToken).WithCancellation(cancellationToken)) {
            using (var reader = new StreamReader(file.Content)) {
                fileCount++;
                await BlacklistTextLoader.AddEntriesAsync(
                    reader,
                    blacklist,
                    line => line.Length == 0 ? null : line,
                    supportsComments: false,
                    cancellationToken);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        _provider.Update(blacklist);
        _logger.LogInformation(
            "Password blacklist refreshed. External files: {FileCount}, unique entries: {EntryCount}.",
            fileCount,
            blacklist.Count);
    }
}
