using System.Linq.Expressions;
using Indice.Configuration;
using Indice.Features.Agents.Core.Data;

namespace Indice.Features.Agents.Core.Models;

/// <summary>
/// Knowledge base categories are internal, free-form paths (e.g. <c>Acme/Faq/Cards</c>) that organize the documents in a tree.
/// A conversation grounded on a path only sees the documents of that path or nested under it.
/// </summary>
public static class CategoryPath
{
    /// <summary>The separator of the segments of a category path.</summary>
    public const char Separator = '/';

    /// <summary>The maximum length of a category path, shared by the document column and input validation.</summary>
    public const int MaxLength = TextSizePresets.M256;

    /// <summary>Trims every segment and drops the empty ones (<c> /Acme / Faq/ </c> becomes <c>Acme/Faq</c>); <c>null</c> when nothing is left.</summary>
    public static string? Normalize(string? path) {
        if (string.IsNullOrWhiteSpace(path)) {
            return null;
        }
        var segments = path.Split(Separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 0 ? null : string.Join(Separator, segments);
    }

    /// <summary>
    /// The part of <paramref name="category"/> below <paramref name="scope"/> (<c>Acme/Faq</c> under <c>Acme</c> is <c>Faq</c>),
    /// so that a scoped conversation never echoes the scope itself; <c>null</c> for the scope itself or no category.
    /// </summary>
    public static string? GetRelative(string? category, string? scope) {
        if (string.IsNullOrEmpty(category) || string.Equals(category, scope, StringComparison.OrdinalIgnoreCase)) {
            return null;
        }
        return !string.IsNullOrEmpty(scope) && category.StartsWith(scope + Separator, StringComparison.OrdinalIgnoreCase)
            ? category[(scope.Length + 1)..]
            : category;
    }

    /// <summary>
    /// Keeps the documents whose category is <paramref name="scope"/> or nested under it (<c>Acme</c> never matches <c>AcmeCorp</c>);
    /// documents without a category are excluded. No filter when the normalized scope is empty.
    /// </summary>
    /// <remarks>
    /// StartsWith translates to an escaped <c>LIKE 'prefix%'</c>, so wildcards in the scope are matched literally. Matching follows the
    /// collation of the database, which is case-insensitive by default (<c>Acme</c> matches <c>acme/Faq</c>); categories are not
    /// supported on a case-sensitive database, where the cached discovery of differently cased scopes would be shared.
    /// </remarks>
    public static IQueryable<DbDocument> WithinCategory(this IQueryable<DbDocument> documents, string? scope) =>
        Normalize(scope) is { } path ? documents.Where(IsWithin<DbDocument>(document => document.Category, path)) : documents;

    /// <summary>Keeps the chunks of the documents within <paramref name="scope"/>; see <see cref="WithinCategory(IQueryable{DbDocument}, string?)"/>.</summary>
    public static IQueryable<DbChunk> WithinCategory(this IQueryable<DbChunk> chunks, string? scope) =>
        Normalize(scope) is { } path ? chunks.Where(IsWithin<DbChunk>(chunk => chunk.Document.Category, path)) : chunks;

    /// <summary>Keeps the prompt suggestions within <paramref name="scope"/>; see <see cref="WithinCategory(IQueryable{DbDocument}, string?)"/>.</summary>
    public static IQueryable<DbPromptSuggestion> WithinCategory(this IQueryable<DbPromptSuggestion> suggestions, string? scope) =>
        Normalize(scope) is { } path ? suggestions.Where(IsWithin<DbPromptSuggestion>(suggestion => suggestion.Category, path)) : suggestions;

    /// <summary>Keeps the cataloged categories within <paramref name="scope"/> (the scope itself included); see <see cref="WithinCategory(IQueryable{DbDocument}, string?)"/>.</summary>
    public static IQueryable<DbKnowledgeCategory> WithinCategory(this IQueryable<DbKnowledgeCategory> categories, string? scope) =>
        Normalize(scope) is { } path ? categories.Where(IsWithin<DbKnowledgeCategory>(category => category.Path, path)) : categories;

    /// <summary>Keeps the cataloged categories nested under <paramref name="scope"/>, the scope itself excluded; all of them without a scope.</summary>
    public static IQueryable<DbKnowledgeCategory> BelowCategory(this IQueryable<DbKnowledgeCategory> categories, string? scope) {
        if (Normalize(scope) is not { } path) {
            return categories;
        }
        var nestedPrefix = path + Separator;
        return categories.Where(category => category.Path.StartsWith(nestedPrefix));
    }

    /// <summary>The path of the parent of <paramref name="path"/> (<c>Acme</c> for <c>Acme/Faq</c>); <c>null</c> for a top level path or no path.</summary>
    public static string? GetParent(string? path) {
        path = Normalize(path);
        var index = path?.LastIndexOf(Separator) ?? -1;
        return index > 0 ? path![..index] : null;
    }

    /// <summary>The number of segments of <paramref name="path"/>; <c>0</c> for no path.</summary>
    public static int GetDepth(string? path) => Normalize(path) is { } normalized ? normalized.Count(c => c == Separator) + 1 : 0;

    /// <summary>
    /// <paramref name="path"/> and its ancestors, top level first (<c>Acme</c>, <c>Acme/Faq</c>, <c>Acme/Faq/Cards</c> for <c>Acme/Faq/Cards</c>);
    /// empty for no path.
    /// </summary>
    public static IReadOnlyList<string> GetChain(string? path) {
        if (Normalize(path) is not { } normalized) {
            return [];
        }
        var segments = normalized.Split(Separator);
        var chain = new string[segments.Length];
        for (var i = 0; i < segments.Length; i++) {
            chain[i] = string.Join(Separator, segments, 0, i + 1);
        }
        return chain;
    }

    /// <summary>Whether <paramref name="path"/> is <paramref name="ancestor"/> or nested under it, case-insensitively.</summary>
    public static bool IsWithin(string? path, string? ancestor) =>
        string.IsNullOrEmpty(ancestor) ||
        (!string.IsNullOrEmpty(path) && (string.Equals(path, ancestor, StringComparison.OrdinalIgnoreCase) || path.StartsWith(ancestor + Separator, StringComparison.OrdinalIgnoreCase)));

    private static Expression<Func<T, bool>> IsWithin<T>(Expression<Func<T, string?>> category, string path) {
        var nestedPrefix = path + Separator;
        Expression<Func<string?, bool>> isWithin = value => value == path || value!.StartsWith(nestedPrefix);
        var body = new ReplaceParameterVisitor(isWithin.Parameters[0], category.Body).Visit(isWithin.Body);
        return Expression.Lambda<Func<T, bool>>(body, category.Parameters);
    }

    private sealed class ReplaceParameterVisitor(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == parameter ? replacement : base.VisitParameter(node);
    }
}
