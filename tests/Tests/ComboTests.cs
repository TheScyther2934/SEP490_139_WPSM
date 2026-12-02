using Application.Persistence;
using Application.UseCases.Configuration;
using Application.UseCases.EventBooking;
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

/// <summary>Shared combos (A-21): any hall, suggested by hall size, lines fixed or per table, tables within the hall capacity.</summary>
public sealed class ComboTests : IDisposable
{
    private const int AdminId = 1, ManagerId = 2;
    private static DateOnly Today => VietnamTime.GetVietnamToday();
    private readonly WpsmDbContext _db = TestFixtures.NewDb();

    public ComboTests()
    {
        _db.Users.AddRange(TestFixtures.NewUser(AdminId, "Admin"), TestFixtures.NewUser(ManagerId, "Manager", "manager@test.local"));
        var small = TestFixtures.NewHall(1, "Sảnh Vườn Ngọc");
        small.MinCapacity = 200; small.MaxCapacity = 350;
        var large = TestFixtures.NewHall(2, "Sảnh Hoàng Gia");
        large.MinCapacity = 600; large.MaxCapacity = 900;
        _db.Halls.AddRange(small, large);
        _db.Slots.AddRange(TestFixtures.NewSlot(1, 1, "Evening"), TestFixtures.NewSlot(2, 2, "Evening"));
        _db.ServiceCatalogItems.AddRange(
            TestFixtures.NewCatalogItem(10, "Thuê sảnh", "Hall", "Gói", 30_000_000m),
            TestFixtures.NewCatalogItem(11, "Thực đơn cao cấp", "Catering", "Bàn", 4_500_000m),
            TestFixtures.NewCatalogItem(12, "Ghế Chiavari", "Furniture", "Ghế", 150_000m),
            TestFixtures.NewCatalogItem(13, "MC song ngữ", "MC", "Người", 8_000_000m),
            TestFixtures.NewCatalogItem(14, "Pháo hoa cũ", "Decor", "Gói", 5_000_000m, "Inactive"));
        _db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private SavePackage Save() => new(new PackageStore(_db), new UnitOfWork(_db));
    private static PackageCommand Combo(string name = "Combo Cao cấp", int from = 400, bool active = true, int order = 2) =>
        new(name, "Mô tả", from, order, active, [new(11, 1, true), new(12, 10, true), new(13, 1, false)]);

    [Fact]
    public void Tables_follow_the_hall_and_bigger_halls_get_higher_combos()
    {
        Assert.Equal((20, 35), PackagePolicy.TableRange(200, 350));
        Assert.Equal((21, 21), PackagePolicy.TableRange(205, 209));   // never an empty range
        Assert.Throws<BusinessRuleException>(() => PackagePolicy.EnsureTableCount(36, 200, 350, "Sảnh Vườn Ngọc"));
        Assert.Throws<BusinessRuleException>(() => PackagePolicy.EnsureTableCount(null, 200, 350, "Sảnh Vườn Ngọc"));
        Assert.Equal(400, PackagePolicy.QuantityFor(10, true, 40));

        var combos = new[] { (1, 0, 1), (2, 400, 2), (3, 800, 3) };
        Assert.Equal(1, PackagePolicy.Suggest(combos, 350));   // Vườn Ngọc
        Assert.Equal(2, PackagePolicy.Suggest(combos, 450));   // Pha Lê
        Assert.Equal(2, PackagePolicy.Suggest(combos, 650));   // Kim Cương
        Assert.Equal(3, PackagePolicy.Suggest(combos, 900));   // Hoàng Gia
        Assert.Null(PackagePolicy.Suggest([(2, 400, 2)], 300));
        Assert.Equal(5, PackagePolicy.Suggest([(4, 400, 3), (5, 400, 1)], 500));   // tie: lowest sort order
    }

    [Fact]
    public async Task The_admin_adds_and_changes_a_combo_and_names_are_unique()
    {
        var created = await Save().HandleAsync(null, Combo(), AdminId);
        Assert.Equal(("Combo Cao cấp", 400, 3), (created!.Name, created.SuggestedFromGuests, created.Items.Count));
        Assert.Contains(created.Items, i => i.CatalogItemId == 12 && i.Quantity == 10 && i.PerTable && i.UnitPrice == 150_000m);

        var changed = await Save().HandleAsync(created.PackageId, new PackageCommand("Combo Cao cấp", null, 450, 2, true, [new(13, 1, false), new(11, 1, true)]), AdminId);
        Assert.Equal(new[] { 13, 11 }, changed!.Items.Select(i => i.CatalogItemId));   // the order the Admin gave
        Assert.Equal(450, changed.SuggestedFromGuests);

        var taken = await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, Combo(name: "combo cao cấp"), AdminId));
        Assert.Contains("đã tồn tại", taken.Message);
        Assert.Null(await Save().HandleAsync(99, Combo(), AdminId));
    }

    [Fact]
    public async Task A_combo_refuses_the_hall_rent_turned_off_services_duplicates_and_an_empty_active_list()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, new PackageCommand("A", null, 0, 1, true, [new(10, 1, false)]), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, new PackageCommand("B", null, 0, 1, true, [new(14, 1, false)]), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, new PackageCommand("C", null, 0, 1, true, [new(11, 1, true), new(11, 2, true)]), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, new PackageCommand("D", null, 0, 1, true, []), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, new PackageCommand("", null, 0, 1, false, []), AdminId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(null, new PackageCommand("E", null, -1, 1, false, []), AdminId));
        Assert.NotNull(await Save().HandleAsync(null, new PackageCommand("Nháp", null, 0, 9, false, []), AdminId));   // an empty combo may be saved off
    }

    [Fact]
    public async Task Managers_see_active_combos_and_each_hall_gets_its_suggestion()
    {
        var standard = await Save().HandleAsync(null, Combo("Combo Tiêu chuẩn", 0, order: 1), AdminId);
        var luxury = await Save().HandleAsync(null, Combo("Combo Thượng hạng", 800, order: 3), AdminId);
        await Save().HandleAsync(null, Combo("Combo Tắt", 300, active: false, order: 4), AdminId);

        var offered = await new ListPackages(new PackageStore(_db)).HandleAsync(true);
        Assert.Equal(new[] { "Combo Tiêu chuẩn", "Combo Thượng hạng" }, offered.Select(p => p.Name));
        Assert.Equal(3, (await new ListPackages(new PackageStore(_db)).HandleAsync(false)).Count);   // the Admin sees the one turned off too

        var halls = await new ProjectRepository(_db, new ProjectReadModel(_db)).GetHallsAsync(null);
        Assert.Equal(standard!.PackageId, halls.Single(h => h.HallId == 1).SuggestedPackageId);
        Assert.Equal(luxury!.PackageId, halls.Single(h => h.HallId == 2).SuggestedPackageId);
        Assert.Equal((60, 90), (halls.Single(h => h.HallId == 2).MinTables, halls.Single(h => h.HallId == 2).MaxTables));
    }

    private BookEvent Book() => new(new EventBookingStore(_db), new PasswordService(new PasswordHasher<User>()),
        new EventMessages(_db, new TestFixtures.RecordingEmailOutbox(), new EmailOptions { PublicBaseUrl = "http://test.local" }),
        new UnitOfWork(_db), new ProjectRepository(_db, new ProjectReadModel(_db)));

    private static CreateProjectCommand Signing(string email, string hall, int? packageId, int? tables, int days = 40) =>
        new("Ánh & Minh", email, "0912345678", hall, "tối", Today.AddDays(days), 0, 0, "Cash", null,
            [new(11, "", tables ?? 20, 4_500_000m), new(12, "", (tables ?? 20) * 10, 150_000m)], null, packageId, tables);

    [Fact]
    public async Task Any_hall_can_sign_any_active_combo_and_the_contract_keeps_combo_and_tables()
    {
        var combo = (await Save().HandleAsync(null, Combo("Combo Thượng hạng", 800), AdminId))!.PackageId;

        // The small hall is not suggested this combo but may still take it.
        var created = await Book().HandleAsync(Signing("a@test.vn", "Sảnh Vườn Ngọc", combo, 30), ManagerId);

        var project = await _db.WeddingProjects.AsNoTracking().SingleAsync(p => p.ProjectCode == created.Project.Id);
        Assert.Equal((combo, 30), (project.PackageId!.Value, project.TableCount!.Value));
        Assert.Equal(50_000_000m + 30 * 4_500_000m + 300 * 150_000m, project.CurrentTotal);   // hall price + the lines sent
    }

    [Fact]
    public async Task A_combo_turned_off_or_tables_outside_the_hall_are_refused()
    {
        var combo = (await Save().HandleAsync(null, Combo(), AdminId))!.PackageId;

        await Assert.ThrowsAsync<BusinessRuleException>(() => Book().HandleAsync(Signing("b@test.vn", "Sảnh Vườn Ngọc", combo, 36), ManagerId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Book().HandleAsync(Signing("c@test.vn", "Sảnh Vườn Ngọc", combo, null), ManagerId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Book().HandleAsync(Signing("x@test.vn", "Sảnh Vườn Ngọc", 999, 30), ManagerId));
        await Save().HandleAsync(combo, Combo(active: false), AdminId);
        var off = await Assert.ThrowsAsync<BusinessRuleException>(() => Book().HandleAsync(Signing("d@test.vn", "Sảnh Vườn Ngọc", combo, 30), ManagerId));
        Assert.Contains("ngừng áp dụng", off.Message);

        // Without a combo the tables stay optional for older clients.
        var free = await Book().HandleAsync(Signing("e@test.vn", "Sảnh Vườn Ngọc", null, null, 42), ManagerId);
        Assert.Null((await _db.WeddingProjects.AsNoTracking().SingleAsync(p => p.ProjectCode == free.Project.Id)).PackageId);
    }
}
