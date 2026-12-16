using Indice.Features.Agents.Core.Data;
using Indice.Features.Agents.Core.Models;
using Indice.Features.Agents.Core.Workflows.Ingestion;
using Indice.Types;
using Microsoft.Data.SqlTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Indice.Features.Agents.Core.Services;

/// <inheritdoc/>
public class CategoryCatalogService : ICategoryCatalogService
{
    /// <summary>The maximum number of categories ranked by similarity before the keyword boost, so that matching stays bounded.</summary>
    private const int MaxMatchCandidates = 200;
    /// <summary>The maximum number of categories <see cref="GetSummariesAsync"/> lists.</summary>
    private const int MaxSummaries = 1000;
    /// <summary>The attempts of a save that another one of the same categories (see <see cref="DbKnowledgeCategory.UpdatedAt"/>) got ahead of.</summary>
    private const int MaxConcurrencyAttempts = 3;
    /// <summary>
    /// How long before <see cref="DbKnowledgeCategory.SampledAt"/> a document ingested still counts as possibly missed by the sample: an
    /// ingestion stamps its documents before it commits them, and the clocks of the instances and of the ingestion CLI may differ. Costs one
    /// more check (of the sample only, no model call) of a category whose documents were ingested just before it was sampled.
    /// </summary>
    private static readonly TimeSpan IngestionSkew = TimeSpan.FromMinutes(1);

    private readonly AgentsDbContext _db;
    private readonly ICategoryDescriber _describer;
    private readonly IEmbeddingGenerator<string, Embedding<float>> _embedder;
    private readonly KnowledgeDiscoveryCache _cache;
    private readonly AgentsOptions.CategoryRefreshOptions _refresh;
    private readonly ILogger<CategoryCatalogService> _logger;
    private readonly string _embeddingModel;
    private readonly double _keywordBoost;

    /// <summary>Creates a new <see cref="CategoryCatalogService"/>.</summary>
    public CategoryCatalogService(AgentsDbContext db, ICategoryDescriber describer, IEmbeddingGenerator<string, Embedding<float>> embedder,
        KnowledgeDiscoveryCache cache, IOptions<AgentsOptions> options, ILogger<CategoryCatalogService>? logger = null) {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _describer = describer ?? throw new ArgumentNullException(nameof(describer));
        _embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        ArgumentNullException.ThrowIfNull(options);
        _refresh = options.Value.Discovery.CategoryRefresh;
        _embeddingModel = options.Value.AzureOpenAI.Deployments.Embedding ?? string.Empty;
        _keywordBoost = options.Value.Retrieval.CategoryRouting.KeywordBoost;
        _logger = logger ?? NullLogger<CategoryCatalogService>.Instance;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> SyncAsync(IReadOnlyCollection<string>? categories, CancellationToken cancellationToken = default) {
        for (var attempt = 1; ; attempt++) {
            try {
                return await SyncOnceAsync(categories, cancellationToken);
            } catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyAttempts) {
                // A refresh or a curation saved one of the categories meanwhile; synchronize again from what is stored now.
                DetachCategories();
            }
        }
    }

    private async Task<IReadOnlyList<string>> SyncOnceAsync(IReadOnlyCollection<string>? categories, CancellationToken cancellationToken) {
        Dictionary<string, DocumentCounts> counts;
        HashSet<string> targets;
        List<DbKnowledgeCategory> rows;
        if (categories is null) {
            counts = await CountDocumentsAsync([null], cancellationToken);
            rows = await _db.KnowledgeCategories.ToListAsync(cancellationToken);
            targets = new(counts.Keys, StringComparer.OrdinalIgnoreCase);
            targets.UnionWith(rows.Select(row => row.Path));
        } else {
            targets = new(categories.SelectMany(CategoryPath.GetChain), StringComparer.OrdinalIgnoreCase);
            if (targets.Count == 0) {
                return [];
            }
            // Only the branches of the categories named are recounted: their top level paths hold every path of their chains.
            counts = await CountDocumentsAsync(targets.Where(path => CategoryPath.GetDepth(path) == 1), cancellationToken);
            var paths = targets.ToList();
            rows = await _db.KnowledgeCategories.Where(row => paths.Contains(row.Path)).ToListAsync(cancellationToken);
        }
        var existing = rows.GroupBy(row => row.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var now = DateTimeOffset.UtcNow;
        var stale = new List<string>();
        var changed = false;
        foreach (var path in targets.Order(StringComparer.OrdinalIgnoreCase)) {
            counts.TryGetValue(path, out var count);
            existing.TryGetValue(path, out var row);
            if (count.Total == 0) {
                if (row is null) {
                    continue;
                }
                if (!row.IsLocked) {
                    _db.Remove(row);
                    changed = true;
                } else if (row.DocumentCount != 0 || row.PublicDocumentCount != 0) {
                    // A curated category outlives its documents, so that clearing and ingesting again keeps what was curated.
                    row.DocumentCount = row.PublicDocumentCount = 0;
                    row.UpdatedAt = now;
                    changed = true;
                }
                continue;
            }
            if (row is null) {
                row = new DbKnowledgeCategory {
                    Id = Guid.NewGuid(),
                    Path = path,
                    ParentPath = CategoryPath.GetParent(path),
                    Depth = CategoryPath.GetDepth(path),
                    IsStale = true,
                    UpdatedAt = now,
                };
                _db.Add(row);
                changed = true;
            }
            // Generated from private documents only, which the public must not learn of: withheld until generated from the public ones.
            var withheld = !row.IsLocked && row.PublicDocumentCount == 0 && count.Public > 0 && (row.Description is not null || row.Keywords is { Count: > 0 });
            if (withheld) {
                row.Description = null;
                row.Keywords = null;
                row.SourceHash = null;
            }
            // The documents of the categories named changed; the others are stale when their counts or embedding model are not current, or
            // when a document was ingested after they were last sampled, by a write that published no event (or whose event was lost).
            var isStale = row.IsStale || withheld || categories is not null || row.Embedding is null || row.EmbeddingModel != _embeddingModel
                || row.DocumentCount != count.Total || row.PublicDocumentCount != count.Public
                || row.SampledAt is not { } sampledAt || count.LastIngestedAt > sampledAt - IngestionSkew;
            // Saved for the categories named even when nothing else changes, so that the concurrency token advances and a regeneration that
            // sampled them before the change discards what it generated.
            if (withheld || categories is not null || row.IsStale != isStale || row.DocumentCount != count.Total || row.PublicDocumentCount != count.Public) {
                row.IsStale = isStale;
                row.DocumentCount = count.Total;
                row.PublicDocumentCount = count.Public;
                row.UpdatedAt = now;
                changed = true;
            }
            if (isStale) {
                stale.Add(row.Path);
            }
        }
        if (changed) {
            await _db.SaveChangesAsync(cancellationToken);
            await _cache.InvalidateAsync(CancellationToken.None);
        }
        return stale;
    }

    /// <inheritdoc/>
    public async Task<CategoryRefreshReport> RefreshAsync(IReadOnlyCollection<string>? paths = null, bool force = false, CancellationToken cancellationToken = default) {
        var report = new CategoryRefreshReport();
        var query = _db.KnowledgeCategories.AsNoTracking().Where(row => row.DocumentCount > 0);
        if (paths is not null) {
            var normalized = paths.Select(CategoryPath.Normalize).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (normalized.Count == 0) {
                return report;
            }
            // The paths named are checked whatever their stale flag, which a refresh running at the same time may have cleared.
            query = query.Where(row => normalized.Contains(row.Path));
        } else if (!force) {
            query = query.Where(row => row.IsStale || row.Embedding == null || row.EmbeddingModel != _embeddingModel);
        }
        // Deepest first: a parent is sampled from its subcategories, which are then current.
        var ids = await query.OrderByDescending(row => row.Depth).ThenBy(row => row.Path).Select(row => row.Id).ToListAsync(cancellationToken);
        foreach (var id in ids) {
            try {
                if (await RefreshOneAsync(id, force, cancellationToken)) {
                    report.Refreshed++;
                } else {
                    report.Skipped++;
                }
            } catch (DbUpdateConcurrencyException) {
                // Curated, synchronized or regenerated elsewhere while this was generated: what was saved meanwhile wins (stale ones are hinted again).
                report.Skipped++;
                _logger.LogDebug("The knowledge category {CategoryId} changed while it was regenerated; the regenerated values are discarded.", id);
                DetachCategories();
            } catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) {
                report.Failed++;
                _logger.LogWarning(exception, "Failed to regenerate the knowledge category {CategoryId}; it stays stale.", id);
                _db.ChangeTracker.Clear();
            }
        }
        if (report.Refreshed > 0 || report.Skipped > 0) {
            await _cache.InvalidateAsync(CancellationToken.None);
        }
        return report;
    }

    /// <summary>Regenerates one category; <c>false</c> when there was nothing to regenerate.</summary>
    private async Task<bool> RefreshOneAsync(Guid id, bool force, CancellationToken cancellationToken) {
        var row = await _db.KnowledgeCategories.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (row is null || row.DocumentCount == 0) {
            return false;
        }
        // Before sampling: a document ingested while sampling is then taken for a change the sample may have missed.
        var sampledAt = DateTimeOffset.UtcNow;
        var profile = await LoadProfileAsync(row, cancellationToken);
        var hash = ComputeHash(row, profile);
        if (!force && row.SourceHash == hash && row.Embedding is not null && row.EmbeddingModel == _embeddingModel) {
            // Checked now, so that the documents ingested before are not taken for changes a synchronization missed.
            row.IsStale = false;
            row.SampledAt = sampledAt;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return false;
        }
        if (!row.IsLocked) {
            var description = await _describer.DescribeAsync(profile, cancellationToken);
            row.Description = description.Description;
            row.Keywords = [.. description.Keywords];
        }
        await EmbedAsync(row, profile, cancellationToken);
        row.SourceHash = ComputeHash(row, profile);
        row.IsStale = false;
        row.SampledAt = sampledAt;
        row.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogDebug("Regenerated the knowledge category {CategoryPath}: {Description}", row.Path, row.Description);
        return true;
    }

    /// <inheritdoc/>
    public async Task<ResultSet<KnowledgeCategory>> ListAsync(ListOptions options, string? category = null, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(options);
        var query = _db.KnowledgeCategories.AsNoTracking().WithinCategory(category);
        if (!string.IsNullOrWhiteSpace(options.Search)) {
            var search = options.Search.Trim();
            query = query.Where(row => row.Path.Contains(search)
                || (row.Description != null && row.Description.Contains(search))
                || (row.Keywords != null && row.Keywords.Any(keyword => keyword.Contains(search))));
        }
        var page = await query
            .OrderBy(row => row.Path)
            .Select(row => new {
                row.Id,
                row.Path,
                row.ParentPath,
                row.Depth,
                row.Description,
                row.Keywords,
                row.IsLocked,
                row.DocumentCount,
                row.PublicDocumentCount,
                row.IsStale,
                HasEmbedding = row.Embedding != null,
                row.UpdatedAt,
            })
            .ToResultSetAsync(options, cancellationToken);
        return new ResultSet<KnowledgeCategory>(page.Items.Select(row => new KnowledgeCategory {
            Id = row.Id,
            Path = row.Path,
            ParentPath = row.ParentPath,
            Depth = row.Depth,
            Description = row.Description,
            Keywords = row.Keywords ?? [],
            IsLocked = row.IsLocked,
            DocumentCount = row.DocumentCount,
            PublicDocumentCount = row.PublicDocumentCount,
            IsStale = row.IsStale,
            HasEmbedding = row.HasEmbedding,
            UpdatedAt = row.UpdatedAt,
        }), page.Count);
    }

    /// <inheritdoc/>
    public async Task<KnowledgeCategory?> UpdateAsync(Guid id, string? description, IEnumerable<string>? keywords, bool isLocked, CancellationToken cancellationToken = default) {
        description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (description?.Length > KnowledgeCategory.DescriptionMaxLength) {
            throw new BusinessException($"The description must be at most {KnowledgeCategory.DescriptionMaxLength} characters.", "CATEGORY_DESCRIPTION_TOO_LONG");
        }
        if (isLocked && description is null) {
            throw new BusinessException("A locked category needs a description.", "CATEGORY_DESCRIPTION_REQUIRED");
        }
        var normalizedKeywords = KnowledgeCategory.NormalizeKeywords(keywords);
        for (var attempt = 1; ; attempt++) {
            try {
                return await UpdateOnceAsync(id, description, normalizedKeywords, isLocked, cancellationToken);
            } catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyAttempts) {
                // Synchronized or regenerated meanwhile; curate what is stored now.
                DetachCategories();
            }
        }
    }

    private async Task<KnowledgeCategory?> UpdateOnceAsync(Guid id, string? description, List<string> keywords, bool isLocked, CancellationToken cancellationToken) {
        var row = await _db.KnowledgeCategories.FirstOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (row is null) {
            return null;
        }
        row.Description = description;
        row.Keywords = [.. keywords];
        row.IsLocked = isLocked;
        row.UpdatedAt = DateTimeOffset.UtcNow;
        // Regenerated by the next refresh unless embedded now.
        row.SourceHash = null;
        row.IsStale = true;
        if (description is not null && row.DocumentCount > 0) {
            try {
                var sampledAt = DateTimeOffset.UtcNow;
                var profile = await LoadProfileAsync(row, cancellationToken);
                await EmbedAsync(row, profile, cancellationToken);
                // An unlocked category is regenerated once its documents change, a locked one only re-embedded.
                row.SourceHash = ComputeHash(row, profile);
                row.IsStale = false;
                row.SampledAt = sampledAt;
            } catch (Exception exception) when (exception is not OperationCanceledException) {
                _logger.LogWarning(exception, "Failed to embed the knowledge category {CategoryPath}; it stays stale.", row.Path);
            }
        }
        await _db.SaveChangesAsync(cancellationToken);
        await _cache.InvalidateAsync(CancellationToken.None);
        return new KnowledgeCategory {
            Id = row.Id,
            Path = row.Path,
            ParentPath = row.ParentPath,
            Depth = row.Depth,
            Description = row.Description,
            Keywords = row.Keywords ?? [],
            IsLocked = row.IsLocked,
            DocumentCount = row.DocumentCount,
            PublicDocumentCount = row.PublicDocumentCount,
            IsStale = row.IsStale,
            HasEmbedding = row.Embedding is not null,
            UpdatedAt = row.UpdatedAt,
        };
    }

    /// <inheritdoc/>
    public Task<KnowledgeCategorySummaries> GetSummariesAsync(string? categoryScope, bool includePrivate, CancellationToken cancellationToken = default) {
        var scope = CategoryPath.Normalize(categoryScope);
        var key = $"categories:{(includePrivate ? "all" : "public")}:{scope?.ToUpperInvariant()}";
        return _cache.GetOrCreateAsync(key, async token => {
            var query = _db.KnowledgeCategories.AsNoTracking().WithinCategory(scope).Where(row => row.DocumentCount > 0 && row.Description != null);
            if (!includePrivate) {
                query = query.Where(row => row.PublicDocumentCount > 0);
            }
            var rows = await query
                .OrderBy(row => row.Path)
                .Take(MaxSummaries)
                .Select(row => new { row.Path, row.Depth, row.Description, row.Keywords, row.DocumentCount })
                .ToListAsync(token);
            return new KnowledgeCategorySummaries([.. rows.Select(row => new KnowledgeCategorySummary(row.Path, row.Depth, row.Description!, row.Keywords ?? [], row.DocumentCount))]);
        }, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CategoryMatch>> MatchAsync(ReadOnlyMemory<float> queryVector, string? text, string? categoryScope, bool includeScope, bool includePrivate, int take, CancellationToken cancellationToken = default) {
        if (take <= 0) {
            return [];
        }
        var sqlVector = new SqlVector<float>(queryVector);
        var categories = _db.KnowledgeCategories.AsNoTracking();
        categories = includeScope ? categories.WithinCategory(categoryScope) : categories.BelowCategory(categoryScope);
        if (!includePrivate) {
            categories = categories.Where(row => row.PublicDocumentCount > 0);
        }
        var embedded = categories.Where(row => row.DocumentCount > 0 && row.Embedding != null && row.EmbeddingModel == _embeddingModel);
        var rows = await embedded
            .Select(row => new { row.Path, row.Depth, row.Description, row.Keywords, Distance = EF.Functions.VectorDistance("cosine", row.Embedding!.Value, sqlVector) })
            .OrderBy(row => row.Distance)
            .Take(MaxMatchCandidates)
            .ToListAsync(cancellationToken);
        if (rows.Count == MaxMatchCandidates && !string.IsNullOrWhiteSpace(text)) {
            // Beyond the most similar ones, the categories that the text names a keyword of are candidates too.
            var considered = rows.Select(row => row.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var named = (await embedded.Where(row => row.Keywords != null).Select(row => new { row.Path, row.Keywords }).ToListAsync(cancellationToken))
                .Where(row => !considered.Contains(row.Path) && KnowledgeCategory.NamesAnyKeyword(text, row.Keywords))
                .Select(row => row.Path)
                .ToList();
            if (named.Count > 0) {
                rows.AddRange(await embedded
                    .Where(row => named.Contains(row.Path))
                    .Select(row => new { row.Path, row.Depth, row.Description, row.Keywords, Distance = EF.Functions.VectorDistance("cosine", row.Embedding!.Value, sqlVector) })
                    .ToListAsync(cancellationToken));
            }
        }
        // Ranked as retrieval selects them (see Retriever.SelectCategories), so that the take keeps the ones it would select.
        return [.. rows
            .Select(row => new CategoryMatch(row.Path, row.Depth, row.Description, row.Keywords ?? [], 1 - row.Distance, KnowledgeCategory.NamesAnyKeyword(text, row.Keywords)))
            .OrderByDescending(match => match.GetScore(_keywordBoost))
            .Take(take)];
    }

    /// <summary>
    /// The number of documents, and of public documents, and when the last one was ingested, at or under every category path within
    /// <paramref name="roots"/> (<c>null</c> for every one), case-insensitively like the category filter.
    /// </summary>
    private async Task<Dictionary<string, DocumentCounts>> CountDocumentsAsync(IEnumerable<string?> roots, CancellationToken cancellationToken) {
        var counts = new Dictionary<string, DocumentCounts>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots) {
            var groups = await _db.Set<DbDocument>()
                .AsNoTracking()
                .Where(document => document.Category != null)
                .WithinCategory(root)
                .GroupBy(document => document.Category!)
                .Select(group => new { Category = group.Key, Total = group.Count(), Public = group.Count(document => !document.IsPrivate), LastIngestedAt = group.Max(document => document.IngestedAt) })
                .ToListAsync(cancellationToken);
            foreach (var group in groups) {
                foreach (var path in CategoryPath.GetChain(group.Category)) {
                    counts.TryGetValue(path, out var count);
                    counts[path] = new(count.Total + group.Total, count.Public + group.Public, group.LastIngestedAt > count.LastIngestedAt ? group.LastIngestedAt : count.LastIngestedAt);
                }
            }
        }
        return counts;
    }

    /// <summary>Stops tracking the categories, so that they are read again as stored.</summary>
    private void DetachCategories() {
        foreach (var entry in _db.ChangeTracker.Entries<DbKnowledgeCategory>().ToList()) {
            entry.State = EntityState.Detached;
        }
    }

    private readonly record struct DocumentCounts(int Total, int Public, DateTimeOffset LastIngestedAt);

    /// <summary>
    /// A stable sample of what the documents of <paramref name="row"/> hold, ordered by content hash so that it spreads over them; of its
    /// public documents only when it has any, so that what is generated from it can be shown to every user.
    /// </summary>
    private async Task<CategoryProfile> LoadProfileAsync(DbKnowledgeCategory row, CancellationToken cancellationToken) {
        var publicOnly = row.PublicDocumentCount > 0;
        var maxTitles = Math.Max(_refresh.MaxTitles, 0);
        var maxSamples = Math.Max(_refresh.MaxSamples, 0);

        var subcategories = _db.KnowledgeCategories.AsNoTracking().Where(category => category.ParentPath == row.Path && category.DocumentCount > 0);
        if (publicOnly) {
            subcategories = subcategories.Where(category => category.PublicDocumentCount > 0);
        }
        var subcategoryPaths = await subcategories.OrderBy(category => category.Path).Select(category => category.Path).Take(maxSamples).ToListAsync(cancellationToken);

        var documents = _db.Set<DbDocument>().AsNoTracking().WithinCategory(row.Path);
        var chunks = _db.Set<DbChunk>().AsNoTracking().WithinCategory(row.Path);
        if (publicOnly) {
            documents = documents.Where(document => !document.IsPrivate);
            chunks = chunks.Where(chunk => !chunk.Document.IsPrivate);
        }
        var titles = await documents.OrderBy(document => document.ContentHash).Select(document => document.Title).Take(maxTitles).ToListAsync(cancellationToken);
        var headings = await chunks
            .Where(chunk => chunk.HeadingPath != null && chunk.HeadingPath != string.Empty && !chunk.Content.StartsWith(FaqChunker.QuestionPrefix))
            .GroupBy(chunk => chunk.HeadingPath!)
            .Select(group => new { Heading = group.Key, Order = group.Min(chunk => chunk.ContentHash) })
            .OrderBy(group => group.Order)
            .Take(maxSamples)
            .Select(group => group.Heading)
            .ToListAsync(cancellationToken);
        var questions = await chunks
            .Where(chunk => chunk.Title != null && chunk.Content.StartsWith(FaqChunker.QuestionPrefix))
            .OrderBy(chunk => chunk.ContentHash)
            .Select(chunk => chunk.Title!)
            // Headroom for the questions that more than one document asks.
            .Take(maxSamples * 2)
            .ToListAsync(cancellationToken);
        return new CategoryProfile(
            row.Path,
            [.. subcategoryPaths.Select(path => path[(path.LastIndexOf(CategoryPath.Separator) + 1)..])],
            Sample(titles, maxTitles),
            Sample(headings, maxSamples),
            Sample(questions, maxSamples));
    }

    /// <summary>The distinct values, sorted, so that the same documents always sample the same.</summary>
    private static List<string> Sample(IEnumerable<string> values, int count) => [.. values
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => value.Trim())
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Take(count)
        .Order(StringComparer.Ordinal)];

    private string ComputeHash(DbKnowledgeCategory row, CategoryProfile profile) =>
        row.IsLocked ? profile.ComputeHash(_embeddingModel, row.Description, row.Keywords) : profile.ComputeHash(_embeddingModel);

    private async Task EmbedAsync(DbKnowledgeCategory row, CategoryProfile profile, CancellationToken cancellationToken) {
        var vector = await _embedder.GenerateVectorAsync(profile.FormatEmbeddingText(row.Description, row.Keywords), cancellationToken: cancellationToken);
        row.Embedding = new SqlVector<float>(vector);
        row.EmbeddingModel = _embeddingModel;
    }
}
