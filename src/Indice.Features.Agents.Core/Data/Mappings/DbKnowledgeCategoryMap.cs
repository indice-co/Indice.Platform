using Indice.Configuration;
using Indice.Features.Agents.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Indice.Features.Agents.Core.Data.Mappings;

/// <summary>EF Core configuration for <see cref="DbKnowledgeCategory"/>.</summary>
public class DbKnowledgeCategoryMap : IEntityTypeConfiguration<DbKnowledgeCategory>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<DbKnowledgeCategory> builder) {
        builder.ToTable("KnowledgeCategory", "dex");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Path).HasMaxLength(CategoryPath.MaxLength).IsRequired();
        builder.HasIndex(x => x.Path).IsUnique();
        builder.Property(x => x.ParentPath).HasMaxLength(CategoryPath.MaxLength);
        builder.HasIndex(x => x.ParentPath);
        builder.Property(x => x.Description).HasMaxLength(KnowledgeCategory.DescriptionMaxLength);
        // Unbounded: the JSON escaping of the keywords (quotes, backslashes, non-ASCII letters) has no fixed upper length.
        builder.PrimitiveCollection(x => x.Keywords);
        builder.Property(x => x.SourceHash).HasMaxLength(TextSizePresets.S64).IsFixedLength();
        builder.Property(x => x.EmbeddingModel).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.Embedding).HasColumnType($"vector({AgentsOptions.EmbeddingDimensionsDefault})");
        // So that a regeneration never saves over what was curated or synchronized while it was generating.
        builder.Property(x => x.UpdatedAt).IsConcurrencyToken();
    }
}
