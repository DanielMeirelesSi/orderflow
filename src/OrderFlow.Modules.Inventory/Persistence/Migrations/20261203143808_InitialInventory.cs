using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderFlow.Modules.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inventory_operations",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    response_status = table.Column<int>(type: "integer", nullable: true),
                    response_body = table.Column<string>(type: "text", nullable: true),
                    location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_operations", x => x.key);
                    table.CheckConstraint("ck_inventory_operation_response", "(response_status IS NULL AND response_body IS NULL) OR (response_status IN (200,201) AND response_body IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "inventory_stock",
                columns: table => new
                {
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    physical = table.Column<int>(type: "integer", nullable: false),
                    reserved = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_stock", x => x.product_id);
                    table.CheckConstraint("ck_inventory_balance", "physical >= 0 AND reserved >= 0 AND reserved <= physical");
                });

            migrationBuilder.CreateTable(
                name: "inventory_reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_reservations", x => x.id);
                    table.CheckConstraint("ck_inventory_reservation_quantity", "quantity > 0");
                    table.CheckConstraint("ck_inventory_reservation_status", "status IN ('active','confirmed','cancelled')");
                    table.ForeignKey(
                        name: "FK_inventory_reservations_inventory_stock_product_id",
                        column: x => x.product_id,
                        principalTable: "inventory_stock",
                        principalColumn: "product_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "inventory_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    physical_delta = table.Column<int>(type: "integer", nullable: false),
                    reserved_delta = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventory_movements", x => x.id);
                    table.CheckConstraint("ck_inventory_movement", "quantity > 0 AND ((kind='receipt' AND physical_delta=quantity AND reserved_delta=0 AND reservation_id IS NULL) OR (kind='reserved' AND physical_delta=0 AND reserved_delta=quantity AND reservation_id IS NOT NULL) OR (kind='cancelled' AND physical_delta=0 AND reserved_delta=-quantity AND reservation_id IS NOT NULL) OR (kind='confirmed' AND physical_delta=-quantity AND reserved_delta=-quantity AND reservation_id IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_inventory_movements_inventory_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "inventory_reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inventory_movements_inventory_stock_product_id",
                        column: x => x.product_id,
                        principalTable: "inventory_stock",
                        principalColumn: "product_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_movements_product_id_created_at_id",
                table: "inventory_movements",
                columns: new[] { "product_id", "created_at", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_inventory_movements_reservation_id",
                table: "inventory_movements",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_reservations_product_id_created_at_id",
                table: "inventory_reservations",
                columns: new[] { "product_id", "created_at", "id" });

            // Catalog owns products; only its existing identity is referenced, without mapping it into Inventory's model.
            migrationBuilder.AddForeignKey(
                name: "fk_inventory_stock_catalog_product",
                table: "inventory_stock",
                column: "product_id",
                principalTable: "products",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inventory_movements");

            migrationBuilder.DropTable(
                name: "inventory_operations");

            migrationBuilder.DropTable(
                name: "inventory_reservations");

            migrationBuilder.DropTable(
                name: "inventory_stock");
        }
    }
}
