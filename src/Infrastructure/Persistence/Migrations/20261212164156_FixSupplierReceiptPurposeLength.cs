using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FixSupplierReceiptPurposeLength : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // "SupplierPaymentReceipt" (22 ký tự) không vừa cột Purpose varchar(20) (22001 khi lưu) — đổi thành "SupplierReceipt" (15 ký tự).
            migrationBuilder.Sql("""
                ALTER TABLE "StoredFiles" DROP CONSTRAINT IF EXISTS "CK_StoredFiles_Purpose";
                ALTER TABLE "StoredFiles" ADD CONSTRAINT "CK_StoredFiles_Purpose" CHECK ("Purpose" IN
                    ('SupplierEvidence', 'SettlementReceipt', 'BeoSheet', 'Thumbnail', 'ProofPhoto', 'PaymentReceipt', 'DepositReceipt', 'PaymentEvidence', 'SupplierReceipt'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "StoredFiles" DROP CONSTRAINT IF EXISTS "CK_StoredFiles_Purpose";
                ALTER TABLE "StoredFiles" ADD CONSTRAINT "CK_StoredFiles_Purpose" CHECK ("Purpose" IN
                    ('SupplierEvidence', 'SettlementReceipt', 'BeoSheet', 'Thumbnail', 'ProofPhoto', 'PaymentReceipt', 'DepositReceipt', 'PaymentEvidence', 'SupplierPaymentReceipt'));
                """);
        }
    }
}
