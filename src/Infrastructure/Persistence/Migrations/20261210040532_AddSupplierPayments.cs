using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    SupplierId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Phone = table.Column<string>(type: "character varying(15)", unicode: false, maxLength: 15, nullable: true),
                    ServiceType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "Active"),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.SupplierId);
                    table.CheckConstraint("CK_Suppliers_Status", "\"Status\" IN ('Active', 'Inactive')");
                    table.ForeignKey(
                        name: "FK_Suppliers_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                });

            migrationBuilder.CreateTable(
                name: "SupplierPayments",
                columns: table => new
                {
                    SupplierPaymentId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProjectId = table.Column<int>(type: "integer", nullable: false),
                    SupplierId = table.Column<int>(type: "integer", nullable: false),
                    SpecItemId = table.Column<int>(type: "integer", nullable: true),
                    AddonItemId = table.Column<int>(type: "integer", nullable: true),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "Due"),
                    PaymentMethod = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    ReceiptFilePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReceiptFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ReceiptContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PaidDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    RecordedBy = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPayments", x => x.SupplierPaymentId);
                    table.CheckConstraint("CK_SupplierPayments_Amount", "\"Amount\" > 0");
                    table.CheckConstraint("CK_SupplierPayments_Line", "(\"SpecItemId\" IS NOT NULL) <> (\"AddonItemId\" IS NOT NULL)");
                    table.CheckConstraint("CK_SupplierPayments_Paid", "\"Status\" <> 'Paid' OR (\"PaymentMethod\" IS NOT NULL AND \"PaidDate\" IS NOT NULL AND \"RecordedBy\" IS NOT NULL AND (\"PaymentMethod\" = 'Cash' OR \"ReceiptFilePath\" IS NOT NULL))");
                    table.CheckConstraint("CK_SupplierPayments_Status", "\"Status\" IN ('Due', 'Paid')");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_AddonContractItems_AddonItemId",
                        column: x => x.AddonItemId,
                        principalTable: "AddonContractItems",
                        principalColumn: "AddonItemId");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_SpecItems_SpecItemId",
                        column: x => x.SpecItemId,
                        principalTable: "SpecItems",
                        principalColumn: "SpecItemId");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_Users_RecordedBy",
                        column: x => x.RecordedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_SupplierPayments_WeddingProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "WeddingProjects",
                        principalColumn: "ProjectId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_AddonItemId",
                table: "SupplierPayments",
                column: "AddonItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_CreatedBy",
                table: "SupplierPayments",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_Project",
                table: "SupplierPayments",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_RecordedBy",
                table: "SupplierPayments",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SpecItemId",
                table: "SupplierPayments",
                column: "SpecItemId");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPayments_SupplierId",
                table: "SupplierPayments",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_CreatedBy",
                table: "Suppliers",
                column: "CreatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierPayments");

            migrationBuilder.DropTable(
                name: "Suppliers");
        }
    }
}
