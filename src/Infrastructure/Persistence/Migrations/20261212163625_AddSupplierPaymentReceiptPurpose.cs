using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierPaymentReceiptPurpose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Biên nhận chuyển khoản cho nhà cung cấp (SUPPLIER-PAYMENT): CK_StoredFiles_Purpose lists the allowed purposes (L-30).
            migrationBuilder.Sql("""
                ALTER TABLE "StoredFiles" DROP CONSTRAINT IF EXISTS "CK_StoredFiles_Purpose";
                ALTER TABLE "StoredFiles" ADD CONSTRAINT "CK_StoredFiles_Purpose" CHECK ("Purpose" IN
                    ('SupplierEvidence', 'SettlementReceipt', 'BeoSheet', 'Thumbnail', 'ProofPhoto', 'PaymentReceipt', 'DepositReceipt', 'PaymentEvidence', 'SupplierPaymentReceipt'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "StoredFiles" DROP CONSTRAINT IF EXISTS "CK_StoredFiles_Purpose";
                ALTER TABLE "StoredFiles" ADD CONSTRAINT "CK_StoredFiles_Purpose" CHECK ("Purpose" IN
                    ('SupplierEvidence', 'SettlementReceipt', 'BeoSheet', 'Thumbnail', 'ProofPhoto', 'PaymentReceipt', 'DepositReceipt', 'PaymentEvidence'));
                """);
        }
    }
}
