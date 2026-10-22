using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class LinkDecisionConfiguration : IEntityTypeConfiguration<LinkDecision>
{
    public void Configure(EntityTypeBuilder<LinkDecision> builder)
    {
        builder.ToTable("link_decision");

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();

        builder.Property(l => l.Kind).IsRequired().HasConversion<string>().HasMaxLength(20);

        builder.HasOne<Document>().WithMany().HasForeignKey(l => l.UpstreamDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Document>().WithMany().HasForeignKey(l => l.DownstreamDocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(l => l.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);

        // One decision per pair; changing your mind replaces it (3.5), it never stacks.
        builder.HasIndex(l => new { l.UpstreamDocumentId, l.DownstreamDocumentId }).IsUnique();
    }
}