using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        // Text, not integer: adding or reordering enum members must never change what old rows mean.
        builder.Property(a => a.Action).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.EntityType).IsRequired().HasMaxLength(100);
        builder.Property(a => a.FieldName).HasMaxLength(100);
        // 500 so a rejection reason (max 500) fits in NewValue
        builder.Property(a => a.OldValue).HasMaxLength(500);
        builder.Property(a => a.NewValue).HasMaxLength(500);

        // EntityId is deliberately NOT a foreign key: the same table will describe
        // ReconciliationCase changes in Phase 3.
        builder.HasIndex(a => new { a.EntityType, a.EntityId });

        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}