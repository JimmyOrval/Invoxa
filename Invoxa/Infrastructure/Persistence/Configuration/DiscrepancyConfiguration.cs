using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class DiscrepancyConfiguration : IEntityTypeConfiguration<Discrepancy>
{
    public void Configure(EntityTypeBuilder<Discrepancy> builder)
    {
        builder.ToTable("discrepancy");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.Type).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(d => d.Link).IsRequired().HasConversion<string>().HasMaxLength(40);
        builder.Property(d => d.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Reference).HasMaxLength(100);
        builder.Property(d => d.Fingerprint).IsRequired().HasMaxLength(64);
        builder.Property(d => d.ResolutionNote).HasMaxLength(500);
        builder.Property(d => d.RelatedDocumentIds).IsRequired().HasColumnType("uuid[]");
        builder.Property(d => d.ExplanationText).HasMaxLength(Discrepancy.MaxExplanationLength);
        builder.Property(d => d.ExplanationLanguage).HasConversion<string>().HasMaxLength(20);

        // Restrict, never cascade: deleting a case must not silently destroy human decisions
        // Reconciliation has to move or detach a discrepancy first. case_id is nullable on purpose:
        // a decided discrepancy whose anchor was reopened is dormant (no case) until the anchor returns
        builder.HasOne<ReconciliationCase>().WithMany().HasForeignKey(d => d.CaseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(d => d.DocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(d => d.ResolvedByUserId).OnDelete(DeleteBehavior.Restrict);

        // The same facts are the same discrepancy, whichever case they currently live in.
        builder.HasIndex(d => d.Fingerprint).IsUnique();
        builder.HasIndex(d => d.CaseId);

        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
    }
}