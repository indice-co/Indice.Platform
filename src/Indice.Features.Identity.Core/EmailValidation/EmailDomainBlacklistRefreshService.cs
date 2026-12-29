using Indice.Features.Identity.Core.Blacklists;
using Indice.Features.Identity.Core.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Identity.Core.EmailValidation;

/// <summary>Refreshes embedded, local, and blob email-domain sources into one in-memory snapshot.</summary>
public sealed class EmailDomainBlacklistRefreshService : BackgroundService
{
    private const string ResourceName = "Indice.Features.Identity.Core.EmailValidation.Resources.email_blocklist.conf";

    private readonly EmailBlacklistOptions _options;
    private readonly FileEmailDomainBlacklistProvider _provider;
    private readonly IBlacklistTextFileSource _textFileSource;
    private readonly ILogger<EmailDomainBlacklistRefreshService> _logger;

    /// <summary>Creates a refresh service.</summary>
    public EmailDomainBlacklistRefreshService(
        IOptions<EmailBlacklistOptions> options,
        FileEmailDomainBlacklistProvider provider,
        IBlacklistTextFileSource textFileSource,
        ILogger<EmailDomainBlacklistRefreshService> logger) {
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
        } catch (Exception ex) {
            _logger.LogCritical(ex, "Failed to initialize the email domain blacklist.");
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
                } catch (IOException ex) {
                    _logger.LogError(ex, "Failed to refresh the email domain blacklist; the previous snapshot remains active.");
                } catch (UnauthorizedAccessException ex) {
                    _logger.LogError(ex, "Failed to refresh the email domain blacklist; the previous snapshot remains active.");
                } catch (InvalidOperationException ex) {
                    _logger.LogError(ex, "Failed to refresh the email domain blacklist; the previous snapshot remains active.");
                }
            }
        } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            _logger.LogDebug("Email domain blacklist refresh loop canceled.");
        }
    }

    private async Task RefreshAsync(CancellationToken cancellationToken) {
        var blacklist = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var invalidEntries = 0;
        var fileCount = 0;

        var assembly = typeof(FileEmailDomainBlacklistProvider).Assembly;
        using (var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource not found: {ResourceName}"))
        using (var reader = new StreamReader(stream)) {
            invalidEntries += await BlacklistTextLoader.AddEntriesAsync(
                reader, blacklist, FileEmailDomainBlacklistProvider.Normalize, supportsComments: true, cancellationToken);
        }

        await foreach (var file in _textFileSource.ReadAsync(
                           _options.Directory,
                           _options.SearchPattern,
                           _options.BlobStorage,
                           cancellationToken).WithCancellation(cancellationToken)) {
            using var reader = new StreamReader(file.Content);
            fileCount++;
            invalidEntries += await BlacklistTextLoader.AddEntriesAsync(
                reader, blacklist, FileEmailDomainBlacklistProvider.Normalize, supportsComments: true, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _provider.Update(blacklist);
        _logger.LogInformation(
            "Email domain blacklist refreshed. External files: {FileCount}, unique entries: {EntryCount}, invalid entries: {InvalidCount}.",
            fileCount,
            blacklist.Count,
            invalidEntries);
    }
}
