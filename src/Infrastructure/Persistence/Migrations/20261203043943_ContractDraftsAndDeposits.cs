using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContractDraftsAndDeposits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "ProjectId",
                table: "PaymentRequests",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "ContractDraftId",
                table: "PaymentRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContractDrafts",
                columns: table => new
                {
                    ContractDraftId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Status = table.Column<string>(type: "character varying(20)", unicode: false, maxLength: 20, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    CoupleName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CustomerEmail = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CustomerPhone = table.Column<string>(type: "character varying(15)", unicode: false, maxLength: 15, nullable: true),
                    HallId = table.Column<int>(type: "integer", nullable: false),
                    SlotId = table.Column<int>(type: "integer", nullable: false),
                    EventDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ContractValue = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    DepositAmount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    ManagerId = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: false, defaultValueSql: "(now() at time zone 'utc')"),
                    UpdatedBy = table.Column<int>(type: "integer", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    IssuedBy = table.Column<int>(type: "integer", nullable: true),
                    IssuedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    PriceDay = table.Column<DateOnly>(type: "date", nullable: true),
                    HoldUntil = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    ProjectId = table.Column<int>(type: "integer", nullable: true),
                    ConvertedAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CancelledBy = table.Column<int>(type: "integer", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "timestamp(0) without time zone", precision: 0, nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContractDrafts", x => x.ContractDraftId);
                    table.CheckConstraint("CK_ContractDrafts_Cancelled", "\"Status\" <> 'Cancelled' OR (\"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
                    table.CheckConstraint("CK_ContractDrafts_Converted", "\"Status\" <> 'Converted' OR \"ProjectId\" IS NOT NULL");
                    table.CheckConstraint("CK_ContractDrafts_Issued", "\"Status\" NOT IN ('Issued', 'Converted') OR (\"IssuedAt\" IS NOT NULL AND \"HoldUntil\" IS NOT NULL AND \"PriceDay\" IS NOT NULL)");
                    table.CheckConstraint("CK_ContractDrafts_Money", "\"ContractValue\" > 0 AND \"DepositAmount\" > 0 AND \"DepositAmount\" <= \"ContractValue\"");
                    table.CheckConstraint("CK_ContractDrafts_Status", "\"Status\" IN ('Draft', 'Issued', 'Converted', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Halls_HallId",
                        column: x => x.HallId,
                        principalTable: "Halls",
                        principalColumn: "HallId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Slots_SlotId",
                        column: x => x.SlotId,
                        principalTable: "Slots",
                        principalColumn: "SlotId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Users_CancelledBy",
                        column: x => x.CancelledBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Users_IssuedBy",
                        column: x => x.IssuedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Users_ManagerId",
                        column: x => x.ManagerId,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_Users_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "Users",
                        principalColumn: "UserId");
                    table.ForeignKey(
                        name: "FK_ContractDrafts_WeddingProjects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "WeddingProjects",
                        principalColumn: "ProjectId");
                });

            migrationBuilder.CreateIndex(
                name: "UQ_PaymentRequests_OpenPerDraft",
                table: "PaymentRequests",
                column: "ContractDraftId",
                unique: true,
                filter: "\"ContractDraftId\" IS NOT NULL AND \"Status\" IN ('Draft', 'Issued', 'AwaitingApproval')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentRequests_Owner",
                table: "PaymentRequests",
                sql: "(\"Kind\" = 'Deposit' AND \"ContractDraftId\" IS NOT NULL) OR (\"Kind\" = 'Settlement' AND \"ProjectId\" IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_CancelledBy",
                table: "ContractDrafts",
                column: "CancelledBy");

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_CreatedBy",
                table: "ContractDrafts",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_IssuedBy",
                table: "ContractDrafts",
                column: "IssuedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_ManagerId",
                table: "ContractDrafts",
                column: "ManagerId");

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_SlotId",
                table: "ContractDrafts",
                column: "SlotId");

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_Status_Hold",
                table: "ContractDrafts",
                columns: new[] { "Status", "HoldUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_UpdatedBy",
                table: "ContractDrafts",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "UQ_ContractDrafts_HeldSlot",
                table: "ContractDrafts",
                columns: new[] { "HallId", "SlotId", "EventDate" },
                unique: true,
                filter: "\"Status\" = 'Issued'");

            migrationBuilder.CreateIndex(
                name: "UQ_ContractDrafts_Project",
                table: "ContractDrafts",
                column: "ProjectId",
                unique: true,
                filter: "\"ProjectId\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_PaymentRequests_ContractDrafts_ContractDraftId",
                table: "PaymentRequests",
                column: "ContractDraftId",
                principalTable: "ContractDrafts",
                principalColumn: "ContractDraftId");

            // Payment evidence files (signed contract, transfer screenshots): CK_StoredFiles_Purpose lists the allowed purposes (L-30).
            migrationBuilder.Sql("""
                ALTER TABLE "StoredFiles" DROP CONSTRAINT IF EXISTS "CK_StoredFiles_Purpose";
                ALTER TABLE "StoredFiles" ADD CONSTRAINT "CK_StoredFiles_Purpose" CHECK ("Purpose" IN
                    ('SupplierEvidence', 'SettlementReceipt', 'BeoSheet', 'Thumbnail', 'ProofPhoto', 'PaymentReceipt', 'DepositReceipt', 'PaymentEvidence'));
                """);
            // Drafts are cancelled, never deleted (the payment log refers to them).
            migrationBuilder.Sql("""
                CREATE TRIGGER "TR_ContractDrafts_NoDelete" BEFORE DELETE ON "ContractDrafts" FOR EACH ROW EXECUTE FUNCTION payment_rows_no_delete();
                ALTER TABLE "ContractDrafts" ENABLE ROW LEVEL SECURITY;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "StoredFiles" DROP CONSTRAINT IF EXISTS "CK_StoredFiles_Purpose";
                ALTER TABLE "StoredFiles" ADD CONSTRAINT "CK_StoredFiles_Purpose" CHECK ("Purpose" IN
                    ('SupplierEvidence', 'SettlementReceipt', 'BeoSheet', 'Thumbnail', 'ProofPhoto', 'PaymentReceipt', 'DepositReceipt')) NOT VALID;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_PaymentRequests_ContractDrafts_ContractDraftId",
                table: "PaymentRequests");

            migrationBuilder.DropTable(
                name: "ContractDrafts");

            migrationBuilder.DropIndex(
                name: "UQ_PaymentRequests_OpenPerDraft",
                table: "PaymentRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentRequests_Owner",
                table: "PaymentRequests");

            migrationBuilder.DropColumn(
                name: "ContractDraftId",
                table: "PaymentRequests");

            migrationBuilder.AlterColumn<int>(
                name: "ProjectId",
                table: "PaymentRequests",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
