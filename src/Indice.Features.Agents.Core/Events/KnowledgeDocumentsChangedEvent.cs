using Indice.Events;

namespace Indice.Features.Agents.Core.Events;

/// <summary>How the documents of the knowledge base changed.</summary>
public enum KnowledgeDocumentsChange
{
    /// <summary>A document was ingested, either new or replacing an earlier version of it.</summary>
    Replaced,
    /// <summary>Every document was removed.</summary>
    Cleared,
}

/// <summary>
/// Published by <see cref="Services.DocumentsService"/> once a change of the documents of the knowledge base is committed, so that the
/// category catalog (see <see cref="Services.ICategoryCatalogService"/>) follows it. Custom implementations of
/// <see cref="Services.IDocumentsService"/> should publish it too.
/// </summary>
/// <param name="Change">How the documents changed.</param>
/// <param name="DocumentId">The id of the document ingested; <c>null</c> when every document was removed.</param>
/// <param name="Categories">
/// The category paths whose documents changed: the category of the document ingested and, when it replaced one of another category, the
/// category of the one replaced; empty when every document was removed.
/// </param>
public sealed record KnowledgeDocumentsChangedEvent(KnowledgeDocumentsChange Change, Guid? DocumentId, IReadOnlyList<string> Categories) : IPlatformEvent
{
    /// <summary>A document was ingested into <paramref name="category"/>, replacing one of <paramref name="previousCategory"/> when there was one.</summary>
    public static KnowledgeDocumentsChangedEvent Replaced(Guid documentId, string? category, string? previousCategory = null) =>
        new(KnowledgeDocumentsChange.Replaced, documentId, [.. new[] { category, previousCategory }
            .Select(Models.CategoryPath.Normalize)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)]);

    /// <summary>Every document was removed.</summary>
    public static KnowledgeDocumentsChangedEvent Cleared() => new(KnowledgeDocumentsChange.Cleared, null, []);
}
