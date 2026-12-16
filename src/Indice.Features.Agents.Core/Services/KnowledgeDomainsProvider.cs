using Indice.Features.Agents.Core.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// The subjects of the knowledge agent: the described categories of the knowledge base (<see cref="ICategoryCatalogService"/>) within the
/// scope of the conversation, each as <c>"&lt;path relative to the scope&gt;: &lt;description&gt; (&lt;keywords&gt;)"</c>, so the scope
/// itself is never shown. Categories of private documents only are included, as the router never shows them to the user.
/// </summary>
public sealed class KnowledgeDomainsProvider : IAgentDomainsProvider
{
    private readonly ICategoryCatalogService _catalog;
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embedder;
    private readonly AgentsOptions.DiscoveryOptions _options;
    private readonly ILogger<KnowledgeDomainsProvider> _logger;
    private (string Text, ReadOnlyMemory<float> Vector)? _lastEmbedding;

    /// <summary>Creates a new <see cref="KnowledgeDomainsProvider"/>.</summary>
    public KnowledgeDomainsProvider(ICategoryCatalogService catalog, IEmbeddingGenerator<string, Embedding<float>> embedder, IOptions<AgentsOptions> options,
        ILogger<KnowledgeDomainsProvider>? logger = null) {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        _options = options?.Value.Discovery ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? NullLogger<KnowledgeDomainsProvider>.Instance;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// At most <see cref="AgentsOptions.DiscoveryOptions.MaxRouterCategories"/>: when there are more, the ones closest to
    /// <paramref name="message"/> (by embedding, or naming one of their keywords) and then the broadest ones.
    /// </remarks>
    public async Task<IReadOnlyList<string>> GetDomainsAsync(string? categoryScope, string? message, CancellationToken cancellationToken = default) {
        var max = _options.MaxRouterCategories;
        if (max <= 0) {
            return [];
        }
        var summaries = (await _catalog.GetSummariesAsync(categoryScope, includePrivate: true, cancellationToken)).Items;
        if (summaries.Count <= max) {
            return summaries.Select(summary => Format(summary, categoryScope)).ToList();
        }
        var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(message)) {
            var vector = await EmbedAsync(message, cancellationToken);
            var matches = await _catalog.MatchAsync(vector, message, categoryScope, includeScope: true, take: max, cancellationToken);
            // Half of the budget at most, so that the broad subjects still tell the router what else is covered.
            selected.UnionWith(matches.Take(Math.Max(max / 2, 1)).Select(match => match.Path));
        }
        foreach (var summary in summaries.OrderBy(summary => summary.Depth).ThenBy(summary => summary.Path, StringComparer.Ordinal)) {
            if (selected.Count >= max) {
                break;
            }
            selected.Add(summary.Path);
        }
        return summaries.Where(summary => selected.Contains(summary.Path)).Select(summary => Format(summary, categoryScope)).ToList();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// When a category within the scope names a keyword of <paramref name="message"/>, or its embedding is at least
    /// <see cref="AgentsOptions.DiscoveryOptions.CategoryMatchMinScore"/> similar to it.
    /// </remarks>
    public async Task<bool> CoversAsync(string? categoryScope, string message, CancellationToken cancellationToken = default) {
        if (string.IsNullOrWhiteSpace(message)) {
            return false;
        }
        var vector = await EmbedAsync(message, cancellationToken);
        var best = (await _catalog.MatchAsync(vector, message, categoryScope, includeScope: true, take: 1, cancellationToken)).FirstOrDefault();
        if (best is null) {
            return false;
        }
        _logger.LogDebug("The closest knowledge category to the message is {Category} (similarity {Similarity:F3}, keyword {NamesKeyword}).", best.Path, best.Similarity, best.NamesKeyword);
        return best.NamesKeyword || best.Similarity >= _options.CategoryMatchMinScore;
    }

    /// <summary>A category as the router shows it: its path relative to <paramref name="categoryScope"/>, its description and its keywords.</summary>
    public static string Format(KnowledgeCategorySummary summary, string? categoryScope) {
        ArgumentNullException.ThrowIfNull(summary);
        var relative = CategoryPath.GetRelative(summary.Path, categoryScope);
        var description = summary.Description.Trim().TrimEnd('.');
        var keywords = summary.Keywords.Count > 0 ? $" ({string.Join(", ", summary.Keywords)})" : null;
        return relative is null ? $"{description}{keywords}" : $"{relative}: {description}{keywords}";
    }

    private async Task<ReadOnlyMemory<float>> EmbedAsync(string message, CancellationToken cancellationToken) {
        if (_lastEmbedding is { } last && string.Equals(last.Text, message, StringComparison.Ordinal)) {
            return last.Vector;
        }
        var vector = await _embedder.GenerateVectorAsync(message, cancellationToken: cancellationToken);
        _lastEmbedding = (message, vector);
        return vector;
    }
}
