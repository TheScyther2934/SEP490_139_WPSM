using Domain.Entities;
using Infrastructure.Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>A-11 by customer: events held in the range grouped by customer; they add up to the monthly net revenue rows.</summary>
public sealed class CustomerRevenueTests
{
    private readonly Infrastructure.Persistence.WpsmDbContext _db = TestFixtures.NewDb();
    private static readonly DateOnly From = new(2027, 3, 1), To = new(2027, 3, 31);

    private async Task SeedAsync()
    {
        _db.Users.AddRange(TestFixtures.NewUser(1, "Manager"), TestFixtures.NewUser(9, "Admin", name: "Kế toán A"),
            TestFixtures.NewUser(10, "Customer", "anh@test.vn", "Minh Anh & Quốc Huy"), TestFixtures.NewUser(11, "Customer", "trang@test.vn", "Thu Trang & Đức Nam"));
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.Add(TestFixtures.NewSlot());
        _db.WeddingProjects.AddRange(
            TestFixtures.NewProject(1, "WPSM-A", 10, 1, eventDate: new DateOnly(2027, 3, 10), status: "Locked", baseValue: 200_000_000m),
            TestFixtures.NewProject(2, "WPSM-B", 10, 1, eventDate: new DateOnly(2027, 3, 20), baseValue: 100_000_000m),
            TestFixtures.NewProject(3, "WPSM-C", 11, 1, eventDate: new DateOnly(2027, 3, 15), status: "Settled", baseValue: 150_000_000m),
            TestFixtures.NewProject(4, "WPSM-X", 11, 1, eventDate: new DateOnly(2027, 3, 16), status: "Cancelled", baseValue: 90_000_000m),
            TestFixtures.NewProject(5, "WPSM-L", 11, 1, eventDate: new DateOnly(2027, 4, 2), baseValue: 80_000_000m));
        _db.Payments.AddRange(
            // The deposit of A was paid months before the range: it still counts for the customer.
            new Payment { PaymentId = 1, ProjectId = 1, PaymentType = "Deposit", Status = "Paid", Amount = 60_000_000m, PaidDate = new DateOnly(2026, 11, 2), PaymentMethod = "Bank", RecordedBy = 9 },
            new Payment { PaymentId = 2, ProjectId = 3, PaymentType = "Deposit", Status = "Paid", Amount = 45_000_000m, PaidDate = new DateOnly(2026, 12, 1), PaymentMethod = "Cash", RecordedBy = 9 },
            new Payment { PaymentId = 3, ProjectId = 3, PaymentType = "Settlement", Status = "Paid", Amount = 120_000_000m, PaidDate = new DateOnly(2027, 3, 16), PaymentMethod = "Cash", RecordedBy = 9 },
            new Payment { PaymentId = 4, ProjectId = 2, PaymentType = "Deposit", Status = "Due", Amount = 30_000_000m },
            new Payment { PaymentId = 5, ProjectId = 4, PaymentType = "Deposit", Status = "Paid", Amount = 27_000_000m, PaidDate = new DateOnly(2027, 1, 5), RecordedBy = 9 });
        _db.AddonContracts.Add(new AddonContract
        {
            AddonId = 1, AddonCode = "PS-1", ProjectId = 1, Title = "Thêm bàn", Status = "Confirmed", CreatedBy = 1, CreatedAt = DateTime.UtcNow,
            Items = { new AddonContractItem { AddonItemId = 1, Description = "Bàn tiệc", Quantity = 2, UnitPrice = 5_000_000m } }
        });
        _db.AddonContracts.Add(new AddonContract
        {
            AddonId = 2, AddonCode = "PS-2", ProjectId = 1, Title = "Chờ khách", Status = "PendingCustomer", CreatedBy = 1, CreatedAt = DateTime.UtcNow,
            Items = { new AddonContractItem { AddonItemId = 2, Description = "Pháo hoa", Quantity = 1, UnitPrice = 9_000_000m } }
        });
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task Events_are_grouped_by_customer_with_all_their_payments_and_largest_debt_first()
    {
        await SeedAsync();

        var rows = await new AdminRepository(_db).GetRevenueByCustomerAsync(From, To);

        Assert.Equal(new[] { "Minh Anh & Quốc Huy", "Thu Trang & Đức Nam" }, rows.Select(r => r.CustomerName));
        var anh = rows[0];
        Assert.Equal(new[] { "WPSM-A", "WPSM-B" }, anh.Events.Select(e => e.ProjectCode));
        Assert.Equal((300_000_000m, 10_000_000m, 60_000_000m, 250_000_000m), (anh.ContractValue, anh.AddonValue, anh.Received, anh.Outstanding));
        var deposit = Assert.Single(anh.Payments);   // only paid payments; the deposit paid before the range is included
        Assert.Equal(("WPSM-A", "Tiền đặt cọc", "Bank", 60_000_000m, "Kế toán A"), (deposit.ProjectCode, deposit.Type, deposit.Method, deposit.Amount, deposit.RecordedBy));

        var trang = rows[1];   // the cancelled event and the event of April are not counted
        Assert.Equal(new[] { "WPSM-C" }, trang.Events.Select(e => e.ProjectCode));
        Assert.Equal((165_000_000m, 0m), (trang.Received, trang.Outstanding));   // paid more than the contract: outstanding stays at 0
        Assert.Equal(new[] { "Tiền đặt cọc", "Tất toán" }, trang.Payments.Select(p => p.Type));
    }

    [Fact]
    public async Task The_customer_table_adds_up_to_the_monthly_rows()
    {
        await SeedAsync();
        var repo = new AdminRepository(_db);

        var customers = await repo.GetRevenueByCustomerAsync(From, To);
        var month = Assert.Single((await repo.GetReportAsync(From, To)).Revenue);

        Assert.Equal(month.ContractValue, customers.Sum(c => c.ContractValue));
        Assert.Equal(month.AddonValue, customers.Sum(c => c.AddonValue));
        Assert.Equal(month.Outstanding, customers.Sum(c => c.Outstanding));
    }

    [Fact]
    public async Task A_wrong_range_is_refused_and_an_empty_range_has_no_rows()
    {
        await SeedAsync();
        var repo = new AdminRepository(_db);

        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.GetRevenueByCustomerAsync(To, From));
        await Assert.ThrowsAsync<InvalidOperationException>(() => repo.GetRevenueByCustomerAsync(From, From.AddYears(3)));
        Assert.Empty(await repo.GetRevenueByCustomerAsync(new DateOnly(2027, 6, 1), new DateOnly(2027, 6, 30)));
    }
}
