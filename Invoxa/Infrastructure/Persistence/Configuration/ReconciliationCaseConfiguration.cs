using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class ReconciliationCaseConfiguration : IEntityTypeConfiguration<ReconciliationCase>
{
    public void Configure(EntityTypeBuilder<ReconciliationCase> builder)
    {
        builder.ToTable("reconciliation_case");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.Status).IsRequired().HasConversion<string>().HasMaxLength(20);

        // Four slots, each a foreign key to document. A document can be in at most one case: the unique
        // indexes make the database enforce it (Postgres allows many NULLs in a unique index).
        builder.HasOne<Document>().WithMany().HasForeignKey(c => c.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(c => c.InvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(c => c.PaymentVoucherId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(c => c.BankStatementId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.PurchaseOrderId).IsUnique();
        builder.HasIndex(c => c.InvoiceId).IsUnique();
        builder.HasIndex(c => c.PaymentVoucherId).IsUnique();
        builder.HasIndex(c => c.BankStatementId).IsUnique();
        builder.HasIndex(c => c.Status);

        // Same optimistic concurrency as document: PostgreSQL's xmin, a shadow property with no extra column.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
    }
}