namespace Indice.Features.Agents.Core.Models;

/// <summary>Optional filters applied at retrieval time, derived from the classified <see cref="Intent"/>.</summary>
public class RetrievalFilters
{
    /// <summary>Restrict candidates to chunks in this language, or null for no language filter.</summary>
    public string? Language { get; init; }

    /// <summary>
    /// Restrict candidates to documents whose category is this path or is nested under it (<c>Acme</c> matches <c>Acme</c> and
    /// <c>Acme/Faq</c>, not <c>AcmeCorp</c>); documents without a category are excluded. Null for no scope.
    /// Comes from the <see cref="ChatTopic.Category"/> the conversation is grounded on. See <see cref="CategoryPath"/>.
    /// </summary>
    public string? CategoryScope { get; init; }

    /// <summary>
    /// Whether the private documents are candidates too; <c>false</c> (the default) for the public ones only. Set for a user that may read
    /// them (<see cref="Services.KnowledgeAccess.CanReadPrivate"/>), never for anonymous callers or guests.
    /// </summary>
    public bool IncludePrivate { get; init; }

    /// <summary>
    /// At most this many chunks of a document among the candidates, the closest ones; <c>0</c> (the default) for no cap. Applied before the
    /// top-K is taken, so that one long document does not fill it and leave fewer candidates than asked for.
    /// </summary>
    public int MaxChunksPerDocument { get; init; }
}
