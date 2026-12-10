using Domain.Entities;
using Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

// Danh mục nhà cung cấp (Supplier) và chi phí trả nhà cung cấp theo dòng dịch vụ (SupplierPayment).
public partial class WpsmDbContext
{
    private static void MapSuppliers(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("Suppliers", t => t.HasCheckConstraint("CK_Suppliers_Status", In("Status", SupplierPolicy.Statuses)));
            entity.HasKey(e => e.SupplierId);
            entity.Property(e => e.Name).HasMaxLength(150);
            entity.Property(e => e.Phone).HasMaxLength(15).IsUnicode(false);
            entity.Property(e => e.ServiceType).HasMaxLength(100);
            entity.Property(e => e.Status).HasMaxLength(10).HasDefaultValue("Active");
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne(e => e.CreatedByNavigation).WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });

        modelBuilder.Entity<SupplierPayment>(entity =>
        {
            entity.ToTable("SupplierPayments", t =>
            {
                t.HasCheckConstraint("CK_SupplierPayments_Status", "\"Status\" IN ('Due', 'Paid')");
                t.HasCheckConstraint("CK_SupplierPayments_Amount", "\"Amount\" > 0");
                // Mỗi khoản chi gắn đúng một dòng dịch vụ: SpecItem hoặc AddonContractItem, không cả hai, không để trống.
                t.HasCheckConstraint("CK_SupplierPayments_Line", "(\"SpecItemId\" IS NOT NULL) <> (\"AddonItemId\" IS NOT NULL)");
                // Paid: chuyển khoản bắt buộc có biên nhận, tiền mặt thì không (giống CK_Payment_Paid).
                t.HasCheckConstraint("CK_SupplierPayments_Paid",
                    "\"Status\" <> 'Paid' OR (\"PaymentMethod\" IS NOT NULL AND \"PaidDate\" IS NOT NULL AND \"RecordedBy\" IS NOT NULL AND " +
                    "(\"PaymentMethod\" = 'Cash' OR \"ReceiptFilePath\" IS NOT NULL))");
            });
            entity.HasKey(e => e.SupplierPaymentId);
            entity.HasIndex(e => e.ProjectId, "IX_SupplierPayments_Project");
            entity.Property(e => e.Description).HasMaxLength(300);
            entity.Property(e => e.Amount).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.Status).HasMaxLength(10).HasDefaultValue("Due");
            entity.Property(e => e.PaymentMethod).HasMaxLength(10);
            entity.Property(e => e.ReceiptFilePath).HasMaxLength(500);
            entity.Property(e => e.ReceiptFileName).HasMaxLength(255);
            entity.Property(e => e.ReceiptContentType).HasMaxLength(100);
            entity.Property(e => e.CreatedAt).HasPrecision(0).HasDefaultValueSql(UtcNowSql);
            entity.HasOne(e => e.Project).WithMany(p => p.SupplierPayments).HasForeignKey(e => e.ProjectId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.Supplier).WithMany(s => s.Payments).HasForeignKey(e => e.SupplierId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.SpecItem).WithMany().HasForeignKey(e => e.SpecItemId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.AddonItem).WithMany().HasForeignKey(e => e.AddonItemId).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.CreatedByNavigation).WithMany().HasForeignKey(e => e.CreatedBy).OnDelete(DeleteBehavior.ClientSetNull);
            entity.HasOne(e => e.RecordedByNavigation).WithMany().HasForeignKey(e => e.RecordedBy).OnDelete(DeleteBehavior.ClientSetNull);
        });
    }
}
