using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupplierEvidenceAddonItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AddonItemId",
                table: "SupplierEvidences",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierEvidences_AddonItemId",
                table: "SupplierEvidences",
                column: "AddonItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_SupplierEvidences_AddonContractItems_AddonItemId",
                table: "SupplierEvidences",
                column: "AddonItemId",
                principalTable: "AddonContractItems",
                principalColumn: "AddonItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SupplierEvidences_AddonContractItems_AddonItemId",
                table: "SupplierEvidences");

            migrationBuilder.DropIndex(
                name: "IX_SupplierEvidences_AddonItemId",
                table: "SupplierEvidences");

            migrationBuilder.DropColumn(
                name: "AddonItemId",
                table: "SupplierEvidences");
        }
    }
}
