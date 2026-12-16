using Indice.Events;
using Indice.Features.Agents.Core.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// Keeps the category catalog in step with the documents: synchronizes it at once (counts, new and emptied categories, stale flags), then
/// hints <see cref="CategoryRefreshHostedService"/> to regenerate the stale categories, so that ingestion never waits for a model.
/// Failures are logged and never fail the ingestion; the startup sweep of the worker and the refresh endpoint catch up.
/// </summary>
public sealed class CategoryCatalogEventHandler : IPlatformEventHandler<KnowledgeDocumentsChangedEvent>
{
    private readonly ICategoryCatalogService _catalog;
    private readonly CategoryRefreshQueue _queue;
    private readonly AgentsOptions.CategoryRefreshOptions _refresh;
    private readonly ILogger<CategoryCatalogEventHandler> _logger;

    /// <summary>Creates a new <see cref="CategoryCatalogEventHandler"/>.</summary>
    public CategoryCatalogEventHandler(ICategoryCatalogService catalog, CategoryRefreshQueue queue, IOptions<AgentsOptions> options, ILogger<CategoryCatalogEventHandler> logger) {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _refresh = options?.Value.Discovery.CategoryRefresh ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc/>
    public async Task Handle(KnowledgeDocumentsChangedEvent @event, PlatformEventArgs args) {
        ArgumentNullException.ThrowIfNull(@event);
        IReadOnlyList<string> stale;
        try {
            stale = await _catalog.SyncAsync(@event.Change == KnowledgeDocumentsChange.Cleared ? null : @event.Categories);
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Failed to synchronize the knowledge categories after a {Change} of the documents ({Categories}).", @event.Change, @event.Categories);
            return;
        }
        if (!_refresh.Enabled) {
            return;
        }
        foreach (var path in stale) {
            if (!_queue.TryEnqueue(path)) {
                _logger.LogDebug("The category refresh queue is full; {CategoryPath} stays stale until the next sweep.", path);
            }
        }
    }
}
