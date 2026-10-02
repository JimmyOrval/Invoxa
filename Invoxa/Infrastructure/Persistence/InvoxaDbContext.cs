using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class InvoxaDbContext(DbContextOptions<InvoxaDbContext> options) : DbContext(options)
{
    public DbSet<Vendor> Vendors => Set<Vendor>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<LineItem> LineItems => Set<LineItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InvoxaDbContext).Assembly);
        modelBuilder.Entity<Document>(builder =>
        {
            builder.HasMany(d => d.LineItems)
                .WithOne(li => li.Document)
                .HasForeignKey(li => li.DocumentId);

            builder.Navigation(d => d.LineItems)
                .HasField("_lineItems")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });
    }
}