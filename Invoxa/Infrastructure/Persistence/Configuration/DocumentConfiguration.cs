using System.Text.Json;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("document");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.FileKey).IsRequired().HasMaxLength(500);
        builder.Property(d => d.ExtractionStatus).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.ExtractionError).HasMaxLength(1000);
        builder.Property(d => d.RejectionReason).HasMaxLength(500);
        builder.Property(d => d.DocumentNumber).HasMaxLength(100);
        builder.Property(d => d.TotalAmount).HasColumnType("numeric(18,2)");
        builder.Property(d => d.Currency).HasConversion<string>().HasMaxLength(10);
        builder.Property(d => d.UpstreamReferenceNumber).HasMaxLength(100);
        builder.Property(d => d.CheckNumber).HasMaxLength(100);
        builder.Property(d => d.VendorName).HasMaxLength(200);
        builder.Property(d => d.VendorTaxId).HasMaxLength(100);
        builder.Property(d => d.ImageQuality).HasConversion<string>().HasMaxLength(20);

#pragma warning disable
        builder.Property(d => d.ExtraFields)
            .HasConversion(
                dict => JsonSerializer.Serialize(dict, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<Dictionary<string, string>>(json, (JsonSerializerOptions?)null) ?? new Dictionary<string, string>())
            .HasColumnType("jsonb")
            .Metadata.SetValueComparer(new ValueComparer<Dictionary<string, string>>(
                (a, b) => (a ?? new Dictionary<string, string>()).SequenceEqual(b ?? new Dictionary<string, string>()),
                d => d.Aggregate(0, (hash, kv) => HashCode.Combine(hash, kv.Key, kv.Value)),
                d => new Dictionary<string, string>(d)));
#pragma warning restore

        builder.HasOne(d => d.Vendor)
            .WithMany()
            .HasForeignKey(d => d.VendorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.LineItems)
            .WithOne(li => li.Document)
            .HasForeignKey(li => li.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(d => d.LineItems).UsePropertyAccessMode(PropertyAccessMode.Field);
        
        builder.HasMany(d => d.FieldReviews).WithOne()
            .HasForeignKey(r => r.DocumentId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(d => d.FieldReviews).UsePropertyAccessMode(PropertyAccessMode.Field);
        
        builder.HasIndex(d => d.Status);
        builder.HasIndex(d => new { d.VendorId, d.Type });
        
        // Optimistic concurrency using PostgreSQL's xmin system column (changes on every row update)
        // A shadow property: no field on the domain class and no extra column in the table.
        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();
    }
}