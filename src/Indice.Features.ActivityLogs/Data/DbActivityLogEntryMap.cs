using Indice.Configuration;
using Indice.Features.ActivityLogs.Data;
using Indice.Features.ActivityLogs.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Indice.Features.ActivityLogs.EntityFrameworkCore;

internal class DbActivityLogEntryMap : IEntityTypeConfiguration<DbActivityLogEntry>
{
    public DbActivityLogEntryMap(string schema) {
        Schema = schema ?? throw new ArgumentNullException(nameof(schema));
    }

    // Provider specific annotation names for INCLUDE columns. Each provider ignores the annotations of the other.
    private const string SqlServerIncludeAnnotation = "SqlServer:Include";
    private const string NpgsqlIncludeAnnotation = "Npgsql:IndexInclude";

    public string Schema { get; }

    public void Configure(EntityTypeBuilder<DbActivityLogEntry> builder) {
        // Configure table name and schema.
        builder.ToTable("ActivityLog", Schema);
        // Configure primary key.
        builder.HasKey(x => x.Id);
        // Configure indexes.
        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => x.EventType);
        // Covers the low selectivity list filters, so the newest-first page and its count never touch the wide clustered index.
        string[] listFilterColumns = [nameof(DbActivityLogEntry.Succeeded), nameof(DbActivityLogEntry.ResourceType)];
        builder.HasIndex(x => x.CreatedAt)
               .HasAnnotation(SqlServerIncludeAnnotation, listFilterColumns)
               .HasAnnotation(NpgsqlIncludeAnnotation, listFilterColumns);
        builder.HasIndex(x => x.SubjectId);
        builder.HasIndex(x => x.SubjectName);
        // Used by the user's activity tab (subject as resource) and the resource filter.
        builder.HasIndex(x => x.ResourceId);
        builder.HasIndex(x => x.SessionId);
        builder.HasIndex(x => x.ActionName);
        // Not filtered on purpose: the review flag is a query parameter, so a filtered index would not be matched.
        builder.HasIndex(x => x.Review);
        builder.HasIndex(x => x.Category);
        builder.HasIndex(x => x.Severity);
        // Configure properties.
        builder.Property(x => x.Severity).HasConversion<int>().HasDefaultValue(ActivityLogSeverity.Low).IsRequired();
        builder.Property(x => x.ActionName).HasMaxLength(TextSizePresets.M256);
        builder.Property(x => x.ApplicationId).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.ApplicationName).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.Source).HasMaxLength(TextSizePresets.M512);
        builder.Property(x => x.CountryIsoCode).HasMaxLength(TextSizePresets.S08);
        builder.Property(x => x.Description).HasMaxLength(TextSizePresets.L2048);
        builder.Property(x => x.DeviceId).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.ExtraData).HasJsonConversion();
        builder.Property(x => x.IpAddress).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.Location).HasMaxLength(TextSizePresets.M512);
        builder.Property(x => x.RequestId).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.ResourceId).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.ResourceType).HasMaxLength(TextSizePresets.S64);
        builder.Property(x => x.SessionId).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.SubjectId).HasMaxLength(TextSizePresets.M128);
        builder.Property(x => x.SubjectName).HasMaxLength(TextSizePresets.M512);
        builder.Property(x => x.Succeeded).IsRequired();
        builder.Property(x => x.Review).IsRequired();

        builder.Property(x => x.EventType).IsRequired().HasMaxLength(TextSizePresets.M256);
        builder.Property(x => x.Category).HasMaxLength(TextSizePresets.M256);
    }
}
