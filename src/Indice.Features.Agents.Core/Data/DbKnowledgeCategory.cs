using Indice.Features.Agents.Core.Models;
using Microsoft.Data.SqlTypes;

namespace Indice.Features.Agents.Core.Data;

/// <summary>
/// A category path of the knowledge base: one row for every path that has documents and for every ancestor of it, with what its documents
/// cover (a phrase and keywords) and one embedding of that profile. See <see cref="Services.ICategoryCatalogService"/>.
/// </summary>
public class DbKnowledgeCategory
{
    /// <summary>Primary key.</summary>
    public Guid Id { get; set; }

    /// <summary>The normalized category path (see <see cref="CategoryPath.Normalize"/>), unique.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The path of the parent category; <c>null</c> for a top level category.</summary>
    public string? ParentPath { get; set; }

    /// <summary>The number of segments of <see cref="Path"/>.</summary>
    public int Depth { get; set; }

    /// <summary>What the documents of the category cover, in a single phrase, in <see cref="AgentsOptions.DiscoveryOptions.DefaultLanguage"/>.</summary>
    public string? Description { get; set; }

    /// <summary>Terms that the documents of the category use, stored as a JSON array.</summary>
    public List<string>? Keywords { get; set; }

    /// <summary>Whether <see cref="Description"/> and <see cref="Keywords"/> are curated, so that they are never regenerated.</summary>
    public bool IsLocked { get; set; }

    /// <summary>The number of documents at or under the path.</summary>
    public int DocumentCount { get; set; }

    /// <summary>The number of public documents at or under the path.</summary>
    public int PublicDocumentCount { get; set; }

    /// <summary>The SHA-256 (hex) of what the description and the embedding were generated from; regeneration is skipped while it is unchanged.</summary>
    public string? SourceHash { get; set; }

    /// <summary>Whether the documents changed since the description and the embedding were last generated.</summary>
    public bool IsStale { get; set; }

    /// <summary>The embedding of the profile of the category (path, description, keywords and document titles); <c>null</c> until generated.</summary>
    public SqlVector<float>? Embedding { get; set; }

    /// <summary>The embedding model <see cref="Embedding"/> was generated with.</summary>
    public string? EmbeddingModel { get; set; }

    /// <summary>
    /// When the documents were last sampled for <see cref="SourceHash"/>; <c>null</c> until they are. A document ingested after it (by a write
    /// that published no event) is a change the sample may have missed. Kept apart from <see cref="UpdatedAt"/>, which is set when saved.
    /// </summary>
    public DateTimeOffset? SampledAt { get; set; }

    /// <summary>When the row was last updated; the concurrency token of the row.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
