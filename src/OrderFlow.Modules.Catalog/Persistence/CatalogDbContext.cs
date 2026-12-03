using Microsoft.EntityFrameworkCore;
using OrderFlow.Modules.Catalog.Products;

namespace OrderFlow.Modules.Catalog.Persistence;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var product = modelBuilder.Entity<Product>();
        product.ToTable("products", table =>
        {
            table.HasCheckConstraint("ck_products_sku", "sku ~ '^[A-Z0-9][A-Z0-9_-]{0,31}$'");
            table.HasCheckConstraint("ck_products_name", "length(btrim(name)) > 0 AND name = btrim(name)");
            table.HasCheckConstraint("ck_products_price", "price >= 0.01 AND price <= 99999999.99");
        });
        product.HasKey(p => p.Id);
        product.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        product.Property(p => p.Sku).HasColumnName("sku").HasMaxLength(32).IsRequired();
        product.Property(p => p.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
        product.Property(p => p.Price).HasColumnName("price").HasPrecision(10, 2);
        product.HasIndex(p => p.Sku).IsUnique().HasDatabaseName("ux_products_sku");
    }
}
