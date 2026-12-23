using Microsoft.EntityFrameworkCore;

namespace OrderFlow.Modules.Inventory.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<StockBalance> Stock => Set<StockBalance>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<StockMovement> Movements => Set<StockMovement>();
    public DbSet<OperationReceipt> Operations => Set<OperationReceipt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var stock = modelBuilder.Entity<StockBalance>();
        stock.ToTable("inventory_stock", table => table.HasCheckConstraint("ck_inventory_balance", "physical >= 0 AND reserved >= 0 AND reserved <= physical"));
        stock.HasKey(s => s.ProductId);
        stock.Property(s => s.ProductId).HasColumnName("product_id").ValueGeneratedNever();
        stock.Property(s => s.Physical).HasColumnName("physical");
        stock.Property(s => s.Reserved).HasColumnName("reserved");

        var reservation = modelBuilder.Entity<Reservation>();
        reservation.ToTable("inventory_reservations", table =>
        {
            table.HasCheckConstraint("ck_inventory_reservation_quantity", "quantity > 0");
            table.HasCheckConstraint("ck_inventory_reservation_status", "status IN ('active','confirmed','cancelled')");
        });
        reservation.HasKey(r => r.Id);
        reservation.Property(r => r.Id).HasColumnName("id").ValueGeneratedNever();
        reservation.Property(r => r.ProductId).HasColumnName("product_id");
        reservation.Property(r => r.Quantity).HasColumnName("quantity");
        reservation.Property(r => r.Status).HasColumnName("status").HasMaxLength(16);
        reservation.Property(r => r.CreatedAt).HasColumnName("created_at");
        reservation.HasOne<StockBalance>().WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Restrict);
        reservation.HasIndex(r => new { r.ProductId, r.CreatedAt, r.Id });

        var movement = modelBuilder.Entity<StockMovement>();
        movement.ToTable("inventory_movements", table => table.HasCheckConstraint("ck_inventory_movement",
            "quantity > 0 AND ((kind='receipt' AND physical_delta=quantity AND reserved_delta=0 AND reservation_id IS NULL) OR " +
            "(kind='reserved' AND physical_delta=0 AND reserved_delta=quantity AND reservation_id IS NOT NULL) OR " +
            "(kind='cancelled' AND physical_delta=0 AND reserved_delta=-quantity AND reservation_id IS NOT NULL) OR " +
            "(kind='confirmed' AND physical_delta=-quantity AND reserved_delta=-quantity AND reservation_id IS NOT NULL))"));
        movement.HasKey(m => m.Id);
        movement.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
        movement.Property(m => m.ProductId).HasColumnName("product_id");
        movement.Property(m => m.ReservationId).HasColumnName("reservation_id");
        movement.Property(m => m.Kind).HasColumnName("kind").HasMaxLength(16);
        movement.Property(m => m.Quantity).HasColumnName("quantity");
        movement.Property(m => m.PhysicalDelta).HasColumnName("physical_delta");
        movement.Property(m => m.ReservedDelta).HasColumnName("reserved_delta");
        movement.Property(m => m.CreatedAt).HasColumnName("created_at");
        movement.HasOne<StockBalance>().WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Restrict);
        movement.HasOne<Reservation>().WithMany().HasForeignKey(m => m.ReservationId).OnDelete(DeleteBehavior.Restrict);
        movement.HasIndex(m => new { m.ProductId, m.CreatedAt, m.Id });

        var operation = modelBuilder.Entity<OperationReceipt>();
        operation.ToTable("inventory_operations", table => table.HasCheckConstraint("ck_inventory_operation_response",
            "(response_status IS NULL AND response_body IS NULL) OR (response_status IN (200,201) AND response_body IS NOT NULL)"));
        operation.HasKey(o => o.Key);
        operation.Property(o => o.Key).HasColumnName("key").HasMaxLength(128);
        operation.Property(o => o.Fingerprint).HasColumnName("fingerprint").HasMaxLength(200);
        operation.Property(o => o.ResponseStatus).HasColumnName("response_status");
        operation.Property(o => o.ResponseBody).HasColumnName("response_body").HasColumnType("text");
        operation.Property(o => o.Location).HasColumnName("location").HasMaxLength(100);
    }
}

public sealed class StockBalance
{
    public Guid ProductId { get; set; }
    public int Physical { get; set; }
    public int Reserved { get; set; }
}

public sealed class Reservation
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class StockMovement
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid? ReservationId { get; set; }
    public string Kind { get; set; } = "";
    public int Quantity { get; set; }
    public int PhysicalDelta { get; set; }
    public int ReservedDelta { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class OperationReceipt
{
    public string Key { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public int? ResponseStatus { get; set; }
    public string? ResponseBody { get; set; }
    public string? Location { get; set; }
}
