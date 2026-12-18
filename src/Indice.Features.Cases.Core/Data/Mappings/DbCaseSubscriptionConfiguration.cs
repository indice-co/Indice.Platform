using Indice.Configuration;
using Indice.Features.Cases.Core.Data.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Indice.Features.Cases.Core.Data.Mappings;

internal class DbCaseSubscriptionConfiguration : IEntityTypeConfiguration<DbCaseSubscription>
{
    public void Configure(EntityTypeBuilder<DbCaseSubscription> builder) {
        builder
            .ToTable("CaseSubscription");
        builder
            .HasKey(x => new { x.CaseId, x.UserId, x.IsCustomer });
        builder
            .HasOne<DbCase>()
            .WithMany(x => x.Subscriptions)
            .HasForeignKey(x => x.CaseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder
            .Property(x => x.UserId)
            .HasMaxLength(TextSizePresets.S64);
        builder
            .Property(x => x.Name)
            .HasMaxLength(TextSizePresets.M128);
        builder
            .Property(x => x.Email)
            .HasMaxLength(TextSizePresets.M128);
    }
}
