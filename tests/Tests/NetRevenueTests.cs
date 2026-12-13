using Domain.Entities;
using Infrastructure.Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>A-11 Doanh thu thuần, mở rộng: chi phí nhà cung cấp và lợi nhuận dự kiến theo tháng, cùng công thức
/// EventProfitView.ExpectedProfit dùng cho một sự kiện (L-39) — Revenue = ContractValue + AddonValue, trừ
/// SupplierCost (Paid + Due), không chặn ở 0.</summary>
public sealed class NetRevenueTests
{
    private readonly Infrastructure.Persistence.WpsmDbContext _db = TestFixtures.NewDb();
    private static readonly DateOnly From = new(2026, 12, 1), To = new(2026, 12, 31);

    [Fact]
    public async Task Supplier_cost_is_paid_plus_due_and_profit_can_go_negative()
    {
        _db.Users.AddRange(TestFixtures.NewUser(1, "Manager"), TestFixtures.NewUser(9, "Admin"),
            TestFixtures.NewUser(10, "Customer", "anh@test.vn", "Minh Anh & Quốc Huy"));
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.Add(TestFixtures.NewSlot());
        // A's cost (Paid 30tr + Due 20tr = 50tr) stays under its 100tr revenue; B's cost (90tr) pushes it negative.
        _db.WeddingProjects.AddRange(
            TestFixtures.NewProject(1, "WPSM-A", 10, 1, eventDate: new DateOnly(2026, 12, 10), status: "Locked", baseValue: 100_000_000m),
            TestFixtures.NewProject(2, "WPSM-B", 10, 1, eventDate: new DateOnly(2026, 12, 20), status: "Locked", baseValue: 40_000_000m));
        var supplier = Supplier.Create("Hoa Lan Anh", "0901234567", "Hoa tươi", 1, DateTime.UtcNow);
        _db.Suppliers.Add(supplier);
        await _db.SaveChangesAsync();

        _db.SupplierPayments.AddRange(
            new SupplierPayment { ProjectId = 1, SupplierId = supplier.SupplierId, Description = "Đặt cọc hoa", Amount = 30_000_000m, Status = "Paid", CreatedBy = 1, CreatedAt = DateTime.UtcNow },
            new SupplierPayment { ProjectId = 1, SupplierId = supplier.SupplierId, Description = "Trang trí sân khấu", Amount = 20_000_000m, Status = "Due", CreatedBy = 1, CreatedAt = DateTime.UtcNow },
            new SupplierPayment { ProjectId = 2, SupplierId = supplier.SupplierId, Description = "Thực đơn", Amount = 90_000_000m, Status = "Due", CreatedBy = 1, CreatedAt = DateTime.UtcNow });
        await _db.SaveChangesAsync();

        var report = await new AdminRepository(_db).GetReportAsync(From, To);

        var month = Assert.Single(report.Revenue);
        Assert.Equal(140_000_000m, month.ContractValue);   // 100tr + 40tr
        Assert.Equal(140_000_000m, month.SupplierCost);    // A: 30tr Paid + 20tr Due; B: 90tr Due
        // NetProfit = (A: 100tr - 50tr = 50tr) + (B: 40tr - 90tr = -50tr) = 0, not floored at 0 for B alone.
        Assert.Equal(0m, month.NetProfit);
        Assert.Equal(0m, report.NetProfit);

        // B alone must show a real loss (not clamped to 0) when isolated to its own month.
        var bOnly = await new AdminRepository(_db).GetReportAsync(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 20));
        var bMonth = Assert.Single(bOnly.Revenue);
        Assert.Equal(-50_000_000m, bMonth.NetProfit);
    }
}
