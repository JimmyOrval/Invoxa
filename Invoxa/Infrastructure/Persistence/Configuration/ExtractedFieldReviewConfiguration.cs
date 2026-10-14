using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class ExtractedFieldReviewConfiguration : IEntityTypeConfiguration<ExtractedFieldReview>
{
    public void Configure(EntityTypeBuilder<ExtractedFieldReview> b)
    {
        b.ToTable("extracted_field_review");
        b.HasKey(r => r.Id);
        b.Property(r => r.Id).ValueGeneratedNever();
        b.Property(r => r.FieldName).IsRequired().HasMaxLength(50);
        b.Property(r => r.AiValue).HasMaxLength(500);
        b.Property(r => r.Source).IsRequired().HasConversion<string>().HasMaxLength(20);
        // one review row per field
        b.HasIndex(r => new { r.DocumentId, r.FieldName }).IsUnique();
        
        // Restrict: a user who corrected something must never be deletable out from under the record.
        b.HasOne<AppUser>().WithMany()
            .HasForeignKey(r => r.CorrectedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
    
    
}