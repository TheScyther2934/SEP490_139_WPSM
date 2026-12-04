using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DepositOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomerUserId",
                table: "ContractDrafts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentOption",
                table: "ContractDrafts",
                type: "character varying(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TransferDays",
                table: "ContractDrafts",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TransferRemindedAt",
                table: "ContractDrafts",
                type: "timestamp(0) without time zone",
                precision: 0,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContractDrafts_Customer",
                table: "ContractDrafts",
                column: "CustomerUserId");

            // Requests issued before the three ways to pay were held at the counter's rules (the accountant confirmed them by hand).
            migrationBuilder.Sql("UPDATE \"ContractDrafts\" SET \"PaymentOption\" = 'CounterTransfer' WHERE \"Status\" <> 'Draft' AND \"PaymentOption\" IS NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ContractDrafts_IssuedOption",
                table: "ContractDrafts",
                sql: "\"Status\" NOT IN ('Issued', 'Converted') OR \"PaymentOption\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ContractDrafts_LaterTransfer",
                table: "ContractDrafts",
                sql: "\"PaymentOption\" IS DISTINCT FROM 'LaterTransfer' OR (\"CustomerUserId\" IS NOT NULL AND \"TransferDays\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ContractDrafts_PaymentOption",
                table: "ContractDrafts",
                sql: "\"PaymentOption\" IS NULL OR \"PaymentOption\" IN ('Cash', 'CounterTransfer', 'LaterTransfer')");

            migrationBuilder.AddForeignKey(
                name: "FK_ContractDrafts_Users_CustomerUserId",
                table: "ContractDrafts",
                column: "CustomerUserId",
                principalTable: "Users",
                principalColumn: "UserId");

            // The policy key list is a raw CHECK from InitialPostgresExtras (L-30): the new key would be refused with a 409.
            migrationBuilder.Sql(PolicyTypeCheck(withDepositTransferDays: true));
        }

        private static string PolicyTypeCheck(bool withDepositTransferDays) =>
            "ALTER TABLE \"PolicyConfigs\" DROP CONSTRAINT IF EXISTS \"CK_Policy_Type\"; " +
            "ALTER TABLE \"PolicyConfigs\" ADD CONSTRAINT \"CK_Policy_Type\" CHECK (\"PolicyType\" IN ('SETTLEMENT_DUE_DAYS', 'SUPPLIER_DEADLINE_DAYS', " +
            "'LOCK_DAYS', 'BOOKING_MAX_DAYS', 'BOOKING_MIN_DAYS', 'MAX_DECREASE_RATIO', 'DEPOSIT_RATIO'" +
            (withDepositTransferDays ? ", 'DEPOSIT_TRANSFER_DAYS'" : "") + "));";

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"PolicyConfigs\" WHERE \"PolicyType\" = 'DEPOSIT_TRANSFER_DAYS';");
            migrationBuilder.Sql(PolicyTypeCheck(withDepositTransferDays: false));

            migrationBuilder.DropForeignKey(
                name: "FK_ContractDrafts_Users_CustomerUserId",
                table: "ContractDrafts");

            migrationBuilder.DropIndex(
                name: "IX_ContractDrafts_Customer",
                table: "ContractDrafts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ContractDrafts_IssuedOption",
                table: "ContractDrafts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ContractDrafts_LaterTransfer",
                table: "ContractDrafts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ContractDrafts_PaymentOption",
                table: "ContractDrafts");

            migrationBuilder.DropColumn(
                name: "CustomerUserId",
                table: "ContractDrafts");

            migrationBuilder.DropColumn(
                name: "PaymentOption",
                table: "ContractDrafts");

            migrationBuilder.DropColumn(
                name: "TransferDays",
                table: "ContractDrafts");

            migrationBuilder.DropColumn(
                name: "TransferRemindedAt",
                table: "ContractDrafts");
        }
    }
}
