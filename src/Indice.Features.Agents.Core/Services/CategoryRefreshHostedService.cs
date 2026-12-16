using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// Regenerates the stale categories of the knowledge base in the background (see <see cref="ICategoryCatalogService.RefreshAsync"/>):
/// at startup, after synchronizing the catalog with the documents (which fills it on a deployment that predates it); on the hints of
/// <see cref="CategoryRefreshQueue"/>, collected for up to <see cref="AgentsOptions.CategoryRefreshOptions.BatchTimeout"/> so that a bulk
/// ingest is regenerated once; and every <see cref="AgentsOptions.CategoryRefreshOptions.SweepInterval"/>, after synchronizing the catalog
/// again, on a fixed schedule that the hints do not postpone.
/// </summary>
/// <remarks>
/// Every instance of a farm runs one; two of them may regenerate the same category at the same time, the first one to save winning (the
/// other discards what it generated, see <see cref="Data.DbKnowledgeCategory.UpdatedAt"/>).
/// </remarks>
public sealed class CategoryRefreshHostedService : BackgroundService
{
    private readonly CategoryRefreshQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AgentsOptions.CategoryRefreshOptions _options;
    private readonly ILogger<CategoryRefreshHostedService> _logger;

    /// <summary>Creates a new <see cref="CategoryRefreshHostedService"/>.</summary>
    public CategoryRefreshHostedService(CategoryRefreshQueue queue, IServiceScopeFactory scopeFactory, IOptions<AgentsOptions> options, ILogger<CategoryRefreshHostedService> logger) {
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options?.Value.Discovery.CategoryRefresh ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        if (!_options.Enabled) {
            return;
        }
        // Off the startup path of the host.
        await Task.Yield();
        await RunAsync(paths: null, sync: true, stoppingToken);
        var reader = _queue.Reader;
        var batchSize = Math.Max(_options.BatchSize, 1);
        var sweepInterval = _options.SweepInterval;
        // A fixed schedule, so that a steady stream of hints never postpones the sweep.
        var nextSweep = DateTimeOffset.UtcNow + sweepInterval;
        while (!stoppingToken.IsCancellationRequested) {
            var untilSweep = sweepInterval > TimeSpan.Zero ? nextSweep - DateTimeOffset.UtcNow : Timeout.InfiniteTimeSpan;
            if (sweepInterval > TimeSpan.Zero && untilSweep <= TimeSpan.Zero) {
                // Synchronized too, catching up on the changes whose event failed or was never published.
                await RunAsync(paths: null, sync: true, stoppingToken);
                nextSweep = DateTimeOffset.UtcNow + sweepInterval;
                continue;
            }
            switch (await WaitAsync(reader.WaitToReadAsync, untilSweep, stoppingToken)) {
                case false:
                    // The queue is completed; nothing more will be hinted.
                    return;
                case null:
                    // The sweep is due, or the host is stopping.
                    continue;
            }
            var batch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var deadline = DateTimeOffset.UtcNow + _options.BatchTimeout;
            while (batch.Count < batchSize) {
                while (batch.Count < batchSize && reader.TryRead(out var path)) {
                    batch.Add(path);
                }
                var remaining = deadline - DateTimeOffset.UtcNow;
                if (batch.Count >= batchSize || remaining <= TimeSpan.Zero) {
                    break;
                }
                if (await WaitAsync(reader.WaitToReadAsync, remaining, stoppingToken) is not true) {
                    break;
                }
            }
            if (batch.Count > 0 && !stoppingToken.IsCancellationRequested) {
                await RunAsync(batch, sync: false, stoppingToken);
            }
        }
    }

    /// <summary>
    /// Waits for <paramref name="wait"/> up to <paramref name="timeout"/> (forever when not positive): its result, or <c>null</c> when the
    /// timeout or <paramref name="stoppingToken"/> ends it first.
    /// </summary>
    private static async Task<bool?> WaitAsync(Func<CancellationToken, ValueTask<bool>> wait, TimeSpan timeout, CancellationToken stoppingToken) {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        if (timeout > TimeSpan.Zero) {
            timeoutSource.CancelAfter(timeout);
        }
        try {
            return await wait(timeoutSource.Token);
        } catch (OperationCanceledException) {
            return null;
        }
    }

    private async Task RunAsync(IReadOnlyCollection<string>? paths, bool sync, CancellationToken stoppingToken) {
        try {
            using var scope = _scopeFactory.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<ICategoryCatalogService>();
            if (sync) {
                await catalog.SyncAsync(categories: null, stoppingToken);
            }
            var report = await catalog.RefreshAsync(paths, force: false, stoppingToken);
            if (report.Refreshed > 0 || report.Failed > 0) {
                _logger.LogInformation("Regenerated {Refreshed} knowledge categories ({Skipped} unchanged, {Failed} failed).", report.Refreshed, report.Skipped, report.Failed);
            }
        } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            // The host is stopping; what was not regenerated stays stale for the next start.
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Failed to regenerate the knowledge categories; they stay stale until the next attempt.");
        }
    }
}
