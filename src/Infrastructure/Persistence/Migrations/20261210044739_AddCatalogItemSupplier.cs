using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogItemSupplier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SupplierId",
                table: "ServiceCatalogItems",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCatalogItems_SupplierId",
                table: "ServiceCatalogItems",
                column: "SupplierId");

            migrationBuilder.AddForeignKey(
                name: "FK_ServiceCatalogItems_Suppliers_SupplierId",
                table: "ServiceCatalogItems",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "SupplierId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ServiceCatalogItems_Suppliers_SupplierId",
                table: "ServiceCatalogItems");

            migrationBuilder.DropIndex(
                name: "IX_ServiceCatalogItems_SupplierId",
                table: "ServiceCatalogItems");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "ServiceCatalogItems");
        }
    }
}
