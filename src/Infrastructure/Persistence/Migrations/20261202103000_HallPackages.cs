using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HallPackages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PackageId",
                table: "WeddingProjects",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TableCount",
                table: "WeddingProjects",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ServicePackages",
                columns: table => new
                {
                    PackageId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HallId = table.Column<int>(type: "integer", nullable: false),
                    Tier = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedBy = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServicePackages", x => x.PackageId);
                    table.CheckConstraint("CK_ServicePackages_Tier", "\"Tier\" IN ('Standard', 'Premium', 'Luxury')");
                    table.ForeignKey(
                        name: "FK_ServicePackages_Halls_HallId",
                        column: x => x.HallId,
                        principalTable: "Halls",
                        principalColumn: "HallId");
                    table.ForeignKey(
                        name: "FK_ServicePackages_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "ServicePackageItems",
                columns: table => new
                {
                    PackageItemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PackageId = table.Column<int>(type: "integer", nullable: false),
                    CatalogItemId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    PerTable = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServicePackageItems", x => x.PackageItemId);
                    table.CheckConstraint("CK_ServicePackageItems_Quantity", "\"Quantity\" BETWEEN 1 AND 1000");
                    table.ForeignKey(
                        name: "FK_ServicePackageItems_ServiceCatalogItems_CatalogItemId",
                        column: x => x.CatalogItemId,
                        principalTable: "ServiceCatalogItems",
                        principalColumn: "ItemId");
                    table.ForeignKey(
                        name: "FK_ServicePackageItems_ServicePackages_PackageId",
                        column: x => x.PackageId,
                        principalTable: "ServicePackages",
                        principalColumn: "PackageId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WeddingProjects_PackageId",
                table: "WeddingProjects",
                column: "PackageId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WeddingProjects_TableCount",
                table: "WeddingProjects",
                sql: "\"TableCount\" IS NULL OR \"TableCount\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_ServicePackageItems_CatalogItemId",
                table: "ServicePackageItems",
                column: "CatalogItemId");

            migrationBuilder.CreateIndex(
                name: "UQ_ServicePackageItems_Package_Item",
                table: "ServicePackageItems",
                columns: new[] { "PackageId", "CatalogItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServicePackages_UpdatedBy",
                table: "ServicePackages",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "UQ_ServicePackages_Hall_Tier",
                table: "ServicePackages",
                columns: new[] { "HallId", "Tier" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_WeddingProjects_ServicePackages_PackageId",
                table: "WeddingProjects",
                column: "PackageId",
                principalTable: "ServicePackages",
                principalColumn: "PackageId");

            // Same as every other table on Supabase: no access through the public REST API, only through the application.
            migrationBuilder.Sql("""ALTER TABLE "ServicePackages" ENABLE ROW LEVEL SECURITY;""");
            migrationBuilder.Sql("""ALTER TABLE "ServicePackageItems" ENABLE ROW LEVEL SECURITY;""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WeddingProjects_ServicePackages_PackageId",
                table: "WeddingProjects");

            migrationBuilder.DropTable(
                name: "ServicePackageItems");

            migrationBuilder.DropTable(
                name: "ServicePackages");

            migrationBuilder.DropIndex(
                name: "IX_WeddingProjects_PackageId",
                table: "WeddingProjects");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WeddingProjects_TableCount",
                table: "WeddingProjects");

            migrationBuilder.DropColumn(
                name: "PackageId",
                table: "WeddingProjects");

            migrationBuilder.DropColumn(
                name: "TableCount",
                table: "WeddingProjects");
        }
    }
}
