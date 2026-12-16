using Indice.Configuration;

namespace Indice.Features.Agents.Core.Models;

/// <summary>
/// A category path of the knowledge base as cataloged in <c>dex.KnowledgeCategory</c>: what its documents cover, in a short phrase and a
/// few keywords, derived from what is ingested. It tells the router and the classifier what the assistant can answer, and lets retrieval
/// pick the categories that match a question. See <see cref="Services.ICategoryCatalogService"/>.
/// </summary>
public class KnowledgeCategory
{
    /// <summary>The maximum length of <see cref="Description"/>, shared by the column and input validation.</summary>
    public const int DescriptionMaxLength = TextSizePresets.M512;

    /// <summary>The maximum number of <see cref="Keywords"/>.</summary>
    public const int MaxKeywords = 12;

    /// <summary>The maximum length of each of the <see cref="Keywords"/>.</summary>
    public const int KeywordMaxLength = TextSizePresets.S64;

    /// <summary>The maximum length of the stored <see cref="Keywords"/> (a JSON array).</summary>
    public const int KeywordsMaxLength = TextSizePresets.L1024;

    /// <summary>The id of the category.</summary>
    public Guid Id { get; set; }

    /// <summary>The normalized category path, e.g. <c>Acme/Faq</c>.</summary>
    public string Path { get; set; } = string.Empty;

    /// <summary>The path of the parent category; <c>null</c> for a top level category.</summary>
    public string? ParentPath { get; set; }

    /// <summary>The number of segments of <see cref="Path"/>.</summary>
    public int Depth { get; set; }

    /// <summary>What the documents of the category cover, in a single phrase; <c>null</c> until it is generated.</summary>
    public string? Description { get; set; }

    /// <summary>Terms that the documents of the category use (product names, codes, subjects).</summary>
    public IReadOnlyList<string> Keywords { get; set; } = [];

    /// <summary>Whether <see cref="Description"/> and <see cref="Keywords"/> are curated, so that they are never regenerated.</summary>
    public bool IsLocked { get; set; }

    /// <summary>The number of documents at or under the path.</summary>
    public int DocumentCount { get; set; }

    /// <summary>The number of public documents at or under the path.</summary>
    public int PublicDocumentCount { get; set; }

    /// <summary>Whether the documents changed since the description and the embedding were last generated.</summary>
    public bool IsStale { get; set; }

    /// <summary>Whether the category has an embedding, so that retrieval and routing can match questions to it.</summary>
    public bool HasEmbedding { get; set; }

    /// <summary>When the category was last updated.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// Trims the keywords, drops the blank ones, the ones longer than <see cref="KeywordMaxLength"/> and duplicates (case-insensitively),
    /// and keeps at most <see cref="MaxKeywords"/>.
    /// </summary>
    public static List<string> NormalizeKeywords(IEnumerable<string?>? keywords) => keywords is null ? [] : [.. keywords
        .Select(keyword => keyword?.Trim())
        .Where(keyword => !string.IsNullOrEmpty(keyword) && keyword.Length <= KeywordMaxLength)
        .Select(keyword => keyword!)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Take(MaxKeywords)];

    /// <summary>
    /// Whether <paramref name="text"/> names one of the <paramref name="keywords"/> as a whole word (or words), ignoring case and accents,
    /// so that <c>καρτα</c> names <c>Κάρτα</c> but <c>card</c> does not name <c>cards</c>.
    /// </summary>
    public static bool NamesAnyKeyword(string? text, IEnumerable<string>? keywords) {
        if (string.IsNullOrWhiteSpace(text) || keywords is null) {
            return false;
        }
        var folded = Fold(text);
        foreach (var keyword in keywords) {
            if (string.IsNullOrWhiteSpace(keyword)) {
                continue;
            }
            var term = Fold(keyword.Trim());
            for (var index = folded.IndexOf(term, StringComparison.Ordinal); index >= 0; index = folded.IndexOf(term, index + 1, StringComparison.Ordinal)) {
                var end = index + term.Length;
                if ((index == 0 || !char.IsLetterOrDigit(folded[index - 1])) && (end == folded.Length || !char.IsLetterOrDigit(folded[end]))) {
                    return true;
                }
            }
        }
        return false;
    }

    private static string Fold(string value) {
        var decomposed = value.Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder(decomposed.Length);
        foreach (var c in decomposed) {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) {
                // The final sigma folds to the sigma, as an upper case word lowers to the sigma.
                sb.Append(c == 'ς' ? 'σ' : char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }
}
