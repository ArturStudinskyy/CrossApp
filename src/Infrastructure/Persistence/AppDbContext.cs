using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ProductRow> Products => Set<ProductRow>();
    public DbSet<BatchRow> Batches => Set<BatchRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<ProductRow>();
        product.HasKey(row => row.Id);
        product.Property(row => row.Id).HasMaxLength(32).UseCollation("NOCASE");
        product.Property(row => row.Sku).IsRequired().HasMaxLength(50);
        product.Property(row => row.Name).IsRequired().HasMaxLength(200);
        product.Property(row => row.Unit).IsRequired().HasMaxLength(20);
        product.Property(row => row.Quantity).IsRequired();
        product.HasIndex(row => row.Sku).IsUnique();

        var batch = modelBuilder.Entity<BatchRow>();
        batch.HasKey(row => row.Id);
        batch.Property(row => row.ProductId).IsRequired().HasMaxLength(32).UseCollation("NOCASE");
        batch.Property(row => row.Amount).IsRequired();
        batch.Property(row => row.ReceivedAt).IsRequired();
        batch.HasOne(row => row.Product)
            .WithMany(row => row.Batches)
            .HasForeignKey(row => row.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
