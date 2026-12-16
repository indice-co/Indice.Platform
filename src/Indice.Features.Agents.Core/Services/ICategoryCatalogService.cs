using System.ComponentModel;
using Indice.Features.Agents.Core.Models;
using Indice.Types;

namespace Indice.Features.Agents.Core.Services;

/// <summary>
/// The catalog of the categories of the knowledge base (<c>dex.KnowledgeCategory</c>): one entry for every category path that has
/// documents and for each of its ancestors, with what its documents cover (a phrase and keywords, generated from them unless curated) and
/// an embedding of it. It tells the master intent router and the intent classifier what the assistant can answer, and lets retrieval search
/// the categories that match a question first, so that a large category does not crowd the others out.
/// </summary>
/// <remarks>
/// Ingesting or clearing documents publishes a <see cref="Events.KnowledgeDocumentsChangedEvent"/>: its handler synchronizes the catalog at
/// once (<see cref="SyncAsync"/>) and hints a background worker, which regenerates the stale categories in batches
/// (<see cref="RefreshAsync"/>), so that neither ingestion nor chat waits for a model.
/// </remarks>
public interface ICategoryCatalogService
{
    /// <summary>
    /// Synchronizes the catalog with the documents: adds the missing category paths (and their ancestors), recounts their documents, marks
    /// the changed ones stale (a document ingested since a category was last updated included) and removes the ones left without documents,
    /// unless they are curated. Only the top-level branches of <paramref name="categories"/> are recounted.
    /// </summary>
    /// <param name="categories">The category paths whose documents changed (their ancestors follow); <c>null</c> for every category.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The paths of the stale categories among the ones synchronized.</returns>
    Task<IReadOnlyList<string>> SyncAsync(IReadOnlyCollection<string>? categories, CancellationToken cancellationToken = default);

    /// <summary>
    /// Regenerates the description and keywords (unless curated) and the embedding of categories, skipping the ones whose documents sample
    /// the same as when they were last generated.
    /// </summary>
    /// <param name="paths">The category paths to regenerate; <c>null</c> for the stale ones (every one when <paramref name="force"/>).</param>
    /// <param name="force">Regenerates even the categories whose documents have not changed.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<CategoryRefreshReport> RefreshAsync(IReadOnlyCollection<string>? paths = null, bool force = false, CancellationToken cancellationToken = default);

    /// <summary>The categories, ordered by path.</summary>
    /// <param name="options">Paging, and a <see cref="ListOptions.Search"/> term matched against the path, the description and the keywords.</param>
    /// <param name="category">Keeps the categories of this path or nested under it; all of them when <c>null</c>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<ResultSet<KnowledgeCategory>> ListAsync(ListOptions options, string? category = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Curates what a category covers and embeds it again. A locked category keeps its description and keywords whatever its documents;
    /// an unlocked one has them regenerated once its documents change (or now, when <paramref name="description"/> is blank).
    /// </summary>
    /// <param name="id">The id of the category.</param>
    /// <param name="description">What the documents of the category cover, at most <see cref="KnowledgeCategory.DescriptionMaxLength"/> characters.</param>
    /// <param name="keywords">Terms a user would name when asking about the category; normalized by <see cref="KnowledgeCategory.NormalizeKeywords"/>.</param>
    /// <param name="isLocked">Whether the description and keywords are never regenerated.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The category; <c>null</c> when there is none with <paramref name="id"/>.</returns>
    /// <exception cref="BusinessException">The description is too long, or a locked category has none.</exception>
    Task<KnowledgeCategory?> UpdateAsync(Guid id, string? description, IEnumerable<string>? keywords, bool isLocked, CancellationToken cancellationToken = default);

    /// <summary>
    /// The described categories within <paramref name="categoryScope"/> (the scope itself included) that have documents, ordered by path;
    /// cached by <see cref="KnowledgeDiscoveryCache"/>.
    /// </summary>
    /// <param name="categoryScope">The category path the conversation is grounded on; <c>null</c> for the whole knowledge base.</param>
    /// <param name="includePrivate">Whether the categories with private documents only are listed too; only for a user that may read them (<see cref="KnowledgeAccess.CanReadPrivate"/>).</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<KnowledgeCategorySummaries> GetSummariesAsync(string? categoryScope, bool includePrivate, CancellationToken cancellationToken = default);

    /// <summary>
    /// The embedded categories that have documents, the best first by similarity to <paramref name="queryVector"/> plus the keyword boost
    /// (<see cref="CategoryMatch.GetScore"/>); the categories whose keywords <paramref name="text"/> names are matched even beyond the most similar.
    /// </summary>
    /// <param name="queryVector">The embedding of the question.</param>
    /// <param name="text">The question, matched against the keywords of the categories (see <see cref="CategoryMatch.NamesKeyword"/>).</param>
    /// <param name="categoryScope">Keeps the categories nested under this path; all of them when <c>null</c>.</param>
    /// <param name="includeScope">Whether the category of <paramref name="categoryScope"/> itself is matched too.</param>
    /// <param name="includePrivate">Whether the categories with private documents only are matched too; only for a user that may read them.</param>
    /// <param name="take">The maximum number of categories returned.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task<IReadOnlyList<CategoryMatch>> MatchAsync(ReadOnlyMemory<float> queryVector, string? text, string? categoryScope, bool includeScope, bool includePrivate, int take, CancellationToken cancellationToken = default);
}

/// <summary>A described category of the knowledge base.</summary>
/// <param name="Path">The category path.</param>
/// <param name="Depth">The number of segments of the path.</param>
/// <param name="Description">What the documents of the category cover.</param>
/// <param name="Keywords">Terms a user would name when asking about the category.</param>
/// <param name="DocumentCount">The number of documents at or under the path.</param>
public sealed record KnowledgeCategorySummary(string Path, int Depth, string Description, IReadOnlyList<string> Keywords, int DocumentCount);

/// <summary>The described categories within a scope, as cached.</summary>
/// <param name="Items">The categories, ordered by path.</param>
[ImmutableObject(true)]
public sealed record KnowledgeCategorySummaries(IReadOnlyList<KnowledgeCategorySummary> Items);
