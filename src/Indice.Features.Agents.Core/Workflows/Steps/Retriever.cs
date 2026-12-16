using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Services;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Workflows.Steps;

/// <summary>
/// Embeds each rewritten query and retrieves the top-K most cosine-similar chunks via <see cref="IDocumentsService"/>.
/// Unions and deduplicates across rewrites by <c>ChunkId</c>, keeping the highest score.
/// </summary>
/// <remarks>
/// With <see cref="AgentsOptions.CategoryRoutingOptions"/> on, each query is first matched to the categories of the knowledge base nested under
/// the scope of the conversation (<see cref="ICategoryCatalogService.MatchAsync"/>): the best few are searched one by one, together with a small
/// slice of the whole scope, and their chunks are taken in turns, so that a large category does not fill the top-K. Without a matching
/// category, the whole scope is searched as before. At most <see cref="AgentsOptions.RetrievalOptions.MaxChunksPerDocument"/> chunks of a
/// document are kept, so that one long document does not crowd the others out.
/// </remarks>
public sealed class Retriever : Executor<QueryRewriteOutput, RetrievalOutput>
{
    private readonly IDocumentsService _documentsService;
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embedder;
    private readonly ICategoryCatalogService _catalog;
    private readonly AgentsOptions _options;
    private readonly ILogger<Retriever> _logger;

    /// <summary>Creates a new <see cref="Retriever"/>.</summary>
    public Retriever(
        IDocumentsService documentsService,
        IEmbeddingGenerator<string, Embedding<float>> embedder,
        ICategoryCatalogService catalog,
        IOptions<AgentsOptions> options,
        ILogger<Retriever>? logger = null) : base("Retriever") {
        _documentsService = documentsService;
        _embedder = embedder;
        _catalog = catalog;
        _options = options.Value;
        _logger = logger ?? NullLogger<Retriever>.Instance;
    }

    /// <inheritdoc/>
    public override async ValueTask<RetrievalOutput> HandleAsync(
        QueryRewriteOutput queryRewriteOutput, IWorkflowContext context, CancellationToken cancellationToken = default) {
        var filters = queryRewriteOutput.Filters;
        var retrieval = _options.Retrieval;
        var topK = retrieval.NumberOfCandidates;
        var maxPerDocument = retrieval.MaxChunksPerDocument;
        // Capped by the search itself; over-fetched still, for the chunks the lists share and the searches that do not apply the cap.
        var fetch = maxPerDocument > 0 ? topK * 2 : topK;
        var scopeFilters = WithScope(filters, filters.CategoryScope, maxPerDocument);

        var relevantAnswers = new Dictionary<Guid, RetrievedChunk>();
        foreach (var query in queryRewriteOutput.RewrittenQueries) {
            // Embedding dimensions are configured once on the generator registration (AddAgentsCore).
            var vector = await _embedder.GenerateVectorAsync(query, cancellationToken: cancellationToken);
            var categories = await SelectCategoriesAsync(vector, query, filters, cancellationToken);
            var lists = new List<IReadOnlyList<RetrievedChunk>>();
            if (categories.Count == 0) {
                lists.Add(await _documentsService.SearchAsync(vector, scopeFilters, fetch, retrieval.MinScore, cancellationToken));
            } else {
                foreach (var category in categories) {
                    lists.Add(await _documentsService.SearchAsync(vector, WithScope(filters, category, maxPerDocument), fetch, retrieval.MinScore, cancellationToken));
                }
                var globalCandidates = retrieval.CategoryRouting.GlobalCandidates;
                if (globalCandidates > 0) {
                    lists.Add(await _documentsService.SearchAsync(vector, scopeFilters, globalCandidates, retrieval.MinScore, cancellationToken));
                }
            }
            var hits = Interleave(lists, topK, maxPerDocument);
            //kinda optional , but if the same chunk is returned for multiple rewrites, we want to keep the highest score
            //could also become a weighted function of the score and the rewrite rank, but let's keep it simple for now
            foreach (var hit in hits.Where(hit => !relevantAnswers.TryGetValue(hit.Id, out var prior) || hit.Score > prior.Score)) {
                relevantAnswers[hit.Id] = hit;
            }
        }
        var candidates = CapPerDocument(relevantAnswers.Values.OrderByDescending(c => c.Score), maxPerDocument).ToList();
        return new RetrievalOutput(
            queryRewriteOutput.Intent,
            candidates
        );
    }

    /// <summary>The <paramref name="filters"/> scoped to <paramref name="categoryScope"/>, capping the chunks of a document at <paramref name="maxPerDocument"/>.</summary>
    private static RetrievalFilters WithScope(RetrievalFilters filters, string? categoryScope, int maxPerDocument) => new() {
        Language = filters.Language,
        CategoryScope = categoryScope,
        IncludePrivate = filters.IncludePrivate,
        MaxChunksPerDocument = maxPerDocument,
    };

    /// <summary>The categories to search for a query; none (search the whole scope) when category routing is off, nothing matches, or matching fails.</summary>
    private async Task<IReadOnlyList<string>> SelectCategoriesAsync(ReadOnlyMemory<float> vector, string query, RetrievalFilters filters, CancellationToken cancellationToken) {
        var routing = _options.Retrieval.CategoryRouting;
        if (!routing.Enabled || routing.MaxCategories <= 0) {
            return [];
        }
        IReadOnlyList<CategoryMatch> matches;
        try {
            // More than selected, so that the keyword boost and the descendant preference have room to reorder.
            matches = await _catalog.MatchAsync(vector, query, filters.CategoryScope, includeScope: false, filters.IncludePrivate, take: Math.Max(routing.MaxCategories * 4, 10), cancellationToken);
        } catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) {
            _logger.LogWarning(exception, "Failed to match the query to the knowledge categories; searching the whole scope.");
            return [];
        }
        var selected = SelectCategories(matches, routing);
        if (_logger.IsEnabled(LogLevel.Debug)) {
            _logger.LogDebug("Category routing of query {Query}: {Categories} (best matches {Matches}).", query,
                selected.Count > 0 ? string.Join(", ", selected) : "(whole scope)",
                string.Join(", ", matches.Take(5).Select(match => $"{match.Path} {match.GetScore(routing.KeywordBoost):F3}")));
        }
        return selected;
    }

    /// <summary>
    /// The categories to search among <paramref name="matches"/>: at most <see cref="AgentsOptions.CategoryRoutingOptions.MaxCategories"/>,
    /// best first, scoring at least <see cref="AgentsOptions.CategoryRoutingOptions.MinScore"/> and within
    /// <see cref="AgentsOptions.CategoryRoutingOptions.ScoreMargin"/> of the best (keyword boost included); of a category and one nested under
    /// it, the nested one, being narrower.
    /// </summary>
    public static IReadOnlyList<string> SelectCategories(IEnumerable<CategoryMatch> matches, AgentsOptions.CategoryRoutingOptions options) {
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(options);
        var ranked = matches
            .Select(match => (match.Path, Score: match.GetScore(options.KeywordBoost)))
            .Where(match => match.Score >= options.MinScore)
            .OrderByDescending(match => match.Score)
            .ToList();
        if (ranked.Count == 0 || options.MaxCategories <= 0) {
            return [];
        }
        var floor = ranked[0].Score - options.ScoreMargin;
        var selected = new List<string>();
        foreach (var (path, _) in ranked.TakeWhile(match => match.Score >= floor)) {
            if (selected.Any(other => CategoryPath.IsWithin(other, path))) {
                // Narrower one already selected.
                continue;
            }
            selected.RemoveAll(other => CategoryPath.IsWithin(path, other));
            selected.Add(path);
        }
        return selected.Take(options.MaxCategories).ToList();
    }

    /// <summary>
    /// The chunks of <paramref name="lists"/> (each ordered best first) taken in turns, one of each list per round, until
    /// <paramref name="take"/>: without duplicates, and with at most <paramref name="maxPerDocument"/> chunks of a document (<c>0</c> for no cap).
    /// </summary>
    public static IReadOnlyList<RetrievedChunk> Interleave(IReadOnlyList<IReadOnlyList<RetrievedChunk>> lists, int take, int maxPerDocument) {
        ArgumentNullException.ThrowIfNull(lists);
        var result = new List<RetrievedChunk>();
        var seen = new HashSet<Guid>();
        var perDocument = new Dictionary<Guid, int>();
        var positions = new int[lists.Count];
        var exhausted = false;
        while (result.Count < take && !exhausted) {
            exhausted = true;
            for (var i = 0; i < lists.Count && result.Count < take; i++) {
                var list = lists[i];
                while (positions[i] < list.Count) {
                    var chunk = list[positions[i]++];
                    if (!seen.Add(chunk.Id)) {
                        continue;
                    }
                    var documentId = chunk.Source?.Id ?? Guid.Empty;
                    var count = perDocument.GetValueOrDefault(documentId);
                    if (maxPerDocument > 0 && count >= maxPerDocument) {
                        continue;
                    }
                    perDocument[documentId] = count + 1;
                    result.Add(chunk);
                    exhausted = false;
                    break;
                }
            }
        }
        return result;
    }

    /// <summary>The chunks of <paramref name="chunks"/> in order, keeping at most <paramref name="maxPerDocument"/> of a document (<c>0</c> for no cap).</summary>
    public static IEnumerable<RetrievedChunk> CapPerDocument(IEnumerable<RetrievedChunk> chunks, int maxPerDocument) {
        ArgumentNullException.ThrowIfNull(chunks);
        if (maxPerDocument <= 0) {
            return chunks;
        }
        var perDocument = new Dictionary<Guid, int>();
        return chunks.Where(chunk => {
            var documentId = chunk.Source?.Id ?? Guid.Empty;
            var count = perDocument.GetValueOrDefault(documentId);
            perDocument[documentId] = count + 1;
            return count < maxPerDocument;
        });
    }
}


/// <summary>Output payload of <c>Retriever</c>.</summary>
/// <param name="Intent">The classified intent, forwarded from upstream.</param>
/// <param name="Candidates">Top candidates union'd and deduped across all rewritten queries, ordered by cosine similarity.</param>
public record RetrievalOutput(Intent Intent, IReadOnlyList<RetrievedChunk> Candidates);
