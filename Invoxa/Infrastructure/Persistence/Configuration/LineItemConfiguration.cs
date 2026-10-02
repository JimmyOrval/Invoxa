using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public class LineItemConfiguration : IEntityTypeConfiguration<LineItem>
{
    public void Configure(EntityTypeBuilder<LineItem> builder)
    {
        builder.ToTable("line_item");

        builder.HasKey(li => li.Id);
        builder.Property(li => li.Id).ValueGeneratedNever();

        builder.Property(li => li.DocumentId).IsRequired();
        builder.Property(li => li.Description).IsRequired().HasMaxLength(500);
        builder.Property(li => li.Quantity).HasColumnType("numeric(18,4)");
        builder.Property(li => li.UnitPrice).HasColumnType("numeric(18,4)");
    }
}