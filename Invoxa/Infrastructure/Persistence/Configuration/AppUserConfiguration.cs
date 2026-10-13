using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configuration;

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> b)
    {
        b.ToTable("app_user");
        b.HasKey(u => u.Id);

        // Firebase UIDs are at most 128 characters. The unique index is what actually
        // guarantees one identity maps to one user, even if two requests race.
        b.Property(u => u.FirebaseUid).IsRequired().HasMaxLength(128);
        b.HasIndex(u => u.FirebaseUid).IsUnique();

        b.Property(u => u.DisplayName).IsRequired().HasMaxLength(200);
        b.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
    }
}