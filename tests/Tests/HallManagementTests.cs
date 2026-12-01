using Application.Persistence;
using Application.UseCases.EventBooking;
using Application.UseCases.Halls;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Email;
using Infrastructure.Identity;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Infrastructure.UseCases;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>A-20 hall management: the rules on their own, then the use cases on an in-memory database.</summary>
public sealed class HallManagementTests : IDisposable
{
    private const int ManagerId = 2, CustomerId = 5;
    private static DateOnly Today => VietnamTime.GetVietnamToday();
    private readonly WpsmDbContext _db = TestFixtures.NewDb();

    public HallManagementTests()
    {
        _db.Users.AddRange(TestFixtures.NewUser(ManagerId, "Manager", "manager@test.local", "Quản lý Minh"),
            TestFixtures.NewUser(CustomerId, "Customer", "khach@test.local", "Khách Cũ"));
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.AddRange(TestFixtures.NewSlot(1, 1, "Evening"), TestFixtures.NewSlot(2, 1, "Lunch"));
        _db.ServiceCatalogItems.AddRange(
            TestFixtures.NewCatalogItem(10, "Thuê sảnh", "Hall", "Gói", 30_000_000m),
            TestFixtures.NewCatalogItem(11, "Thực đơn", "Catering", "Bàn", 3_500_000m));
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private HallStore Store() => new(_db);
    private static HallCommand Command(string name = "Sảnh Ngọc Trai", int min = 200, int max = 400, decimal price = 40_000_000m, params string[] slots) =>
        new(name, min, max, price, slots.Length > 0 ? slots : ["Trưa", "Tối"]);

    private void SeedEvent(int id, int slotId, DateOnly date, string status = EventStatus.Adjusting)
    {
        _db.WeddingProjects.Add(TestFixtures.NewProject(id, $"WPSM-2026-{id:000}", CustomerId, ManagerId, hallId: 1, slotId: slotId, eventDate: date, status: status));
        _db.SaveChanges();
    }

    // ── Rules ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("", 100, 200, 1)]
    [InlineData("Sảnh A", 0, 200, 1)]
    [InlineData("Sảnh A", 300, 200, 1)]
    [InlineData("Sảnh A", 100, 200, -1)]
    [InlineData("Sảnh A", 100, 200, 1.5)]
    public void Hall_details_are_checked(string name, int min, int max, decimal price) =>
        Assert.Throws<BusinessRuleException>(() => HallPolicy.ValidateHall(name, min, max, price));

    [Fact]
    public void Name_spacing_is_tidied_and_slots_are_stored_in_order()
    {
        Assert.Equal("Sảnh Ngọc Trai", HallPolicy.ValidateHall("  Sảnh   Ngọc Trai ", 100, 200, 0));
        Assert.Equal([HallPolicy.Lunch, HallPolicy.Evening], HallPolicy.NormalizeSlots(["tối", "Trưa", "Evening"]));
        Assert.Throws<BusinessRuleException>(() => HallPolicy.NormalizeSlots([]));
        Assert.Throws<BusinessRuleException>(() => HallPolicy.NormalizeSlots(["Sáng"]));
    }

    [Fact]
    public void A_hall_with_events_to_come_cannot_be_turned_off()
    {
        HallPolicy.EnsureCanDeactivate(0, null, null);
        var refused = Assert.Throws<BusinessRuleException>(() => HallPolicy.EnsureCanDeactivate(2, "WPSM-2026-001", new DateOnly(2027, 1, 9)));
        Assert.Contains("2 sự kiện", refused.Message);
        Assert.Contains("WPSM-2026-001 ngày 09/01/2027", refused.Message);
    }

    // ── Use cases ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Adding_a_hall_creates_its_slots_at_the_standard_times_and_refuses_a_taken_name()
    {
        var created = await new AddHall(Store(), new UnitOfWork(_db)).HandleAsync(Command());

        Assert.True(created.Active);
        Assert.Equal(40_000_000m, created.BasePrice);
        Assert.Equal([("Lunch", new TimeOnly(11, 0), new TimeOnly(14, 0)), ("Evening", new TimeOnly(17, 30), new TimeOnly(21, 30))],
            created.Slots.Select(s => (s.SlotName, s.StartTime, s.EndTime)));

        var taken = await Assert.ThrowsAsync<BusinessRuleException>(() => new AddHall(Store(), new UnitOfWork(_db)).HandleAsync(Command(name: "sảnh hoàng gia")));
        Assert.Equal("Tên sảnh đã tồn tại.", taken.Message);
    }

    [Fact]
    public async Task A_booked_slot_cannot_be_removed_but_an_unused_one_can()
    {
        SeedEvent(1, slotId: 1, Today.AddDays(-30), EventStatus.Cancelled); // a cancelled event still refers to the evening slot

        var refused = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            new UpdateHall(Store(), new UnitOfWork(_db)).HandleAsync(1, Command(name: "Sảnh Hoàng Gia", slots: "Trưa")));
        Assert.Contains("ca Tối", refused.Message);

        var updated = await new UpdateHall(Store(), new UnitOfWork(_db)).HandleAsync(1, Command(name: "Sảnh Hoàng Gia", price: 90_000_000m, slots: "Tối"));
        Assert.Equal(["Evening"], updated!.Slots.Select(s => s.SlotName));
        Assert.Equal(90_000_000m, updated.BasePrice);
        Assert.Single(_db.Slots.AsNoTracking());

        var back = await new UpdateHall(Store(), new UnitOfWork(_db)).HandleAsync(1, Command(name: "Sảnh Hoàng Gia", slots: ["Trưa", "Tối"]));
        Assert.Equal(new TimeOnly(11, 0), back!.Slots.Single(s => s.SlotName == "Lunch").StartTime);
        Assert.Null(await new UpdateHall(Store(), new UnitOfWork(_db)).HandleAsync(99, Command()));
    }

    [Fact]
    public async Task Turning_off_waits_for_the_last_event_to_come_and_hides_the_hall_from_new_contracts()
    {
        SeedEvent(1, slotId: 1, Today.AddDays(20));
        SeedEvent(2, slotId: 2, Today.AddDays(-10), EventStatus.Settled);

        var refused = await Assert.ThrowsAsync<BusinessRuleException>(() => new SetHallStatus(Store(), new UnitOfWork(_db)).HandleAsync(1, false));
        Assert.Contains("WPSM-2026-001", refused.Message);

        _db.WeddingProjects.Single(p => p.ProjectId == 1).Status = EventStatus.Cancelled;
        _db.SaveChanges();
        var off = await new SetHallStatus(Store(), new UnitOfWork(_db)).HandleAsync(1, false);
        Assert.False(off!.Active);
        Assert.Equal(2, off.TotalEvents);
        Assert.Empty(await new ProjectRepository(_db, new ProjectReadModel(_db)).GetHallsAsync(null));

        var on = await new SetHallStatus(Store(), new UnitOfWork(_db)).HandleAsync(1, true);
        Assert.True(on!.Active);
    }

    [Fact]
    public async Task A_new_price_reaches_contracts_signed_afterwards_only()
    {
        var book = new BookEvent(new EventBookingStore(_db), new PasswordService(new PasswordHasher<User>()),
            new EventMessages(_db, new TestFixtures.RecordingEmailOutbox(), new EmailOptions { PublicBaseUrl = "http://test.local" }),
            new UnitOfWork(_db), new ProjectRepository(_db, new ProjectReadModel(_db)));
        CreateProjectCommand Signing(string email, int days) => new("Ánh & Minh", email, "0912345678", "Sảnh Hoàng Gia", "tối", Today.AddDays(days), 0, 0, "Cash", null,
            [new(11, "", 10, 3_500_000m)]);

        var before = await book.HandleAsync(Signing("a@test.vn", 40), ManagerId);
        await new UpdateHall(Store(), new UnitOfWork(_db)).HandleAsync(1, Command(name: "Sảnh Hoàng Gia", price: 70_000_000m, slots: ["Trưa", "Tối"]));
        var after = await book.HandleAsync(Signing("b@test.vn", 41), ManagerId);

        decimal HallLine(string code) => _db.SpecItems.AsNoTracking().Single(s => s.Project.ProjectCode == code && s.CatalogItemId == 10).UnitPrice;
        Assert.Equal(50_000_000m, HallLine(before.Project.Id));
        Assert.Equal(70_000_000m, HallLine(after.Project.Id));
    }
}
