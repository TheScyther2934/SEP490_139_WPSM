using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Xunit;

namespace Tests;

/// <summary>
/// The "addon contract for an existing event" customer lookup: a Manager only sees the events they operate, and the addon page
/// asks for customers that have at least one such event (no dead entries with 0 events).
/// </summary>
public sealed class EventFlowLookupTests
{
    private readonly WpsmDbContext _db = TestFixtures.NewDb();

    private async Task SeedAsync()
    {
        _db.Users.AddRange(
            TestFixtures.NewUser(1, "Customer", "c1@test.local", "Khách Một"),
            TestFixtures.NewUser(2, "Customer", "c2@test.local", "Khách Hai"),
            TestFixtures.NewUser(3, "Customer", "c3@test.local", "Khách Ba"),
            TestFixtures.NewUser(10, "Manager", "m1@test.local", "Quản lý Một"),
            TestFixtures.NewUser(11, "Manager", "m2@test.local", "Quản lý Hai"));
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.Add(TestFixtures.NewSlot());
        _db.WeddingProjects.AddRange(
            TestFixtures.NewProject(14, "WPSM-2026-014", 1, 10, status: "Locked"),
            TestFixtures.NewProject(15, "WPSM-2026-015", 2, 11, status: "Locked"));
        await _db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_addon_lookup_only_returns_customers_with_events_the_manager_operates()
    {
        await SeedAsync();
        var repo = new EventFlowRepository(_db);

        var onlyWithEvents = await repo.SearchCustomersAsync(null, 10, "Manager", onlyWithEvents: true);
        var all = await repo.SearchCustomersAsync(null, 10, "Manager", onlyWithEvents: false);

        var customer = Assert.Single(onlyWithEvents);
        Assert.Equal(1, customer.UserId);
        Assert.Equal("WPSM-2026-014", Assert.Single(customer.Events).EventCode);

        // Without the filter the customer directory is returned, but another manager's events are still hidden.
        Assert.Equal(3, all.Count);
        Assert.All(all.Where(c => c.UserId is 2 or 3), c => Assert.Empty(c.Events));
    }

    [Fact]
    public async Task The_admin_lookup_with_events_returns_every_customer_that_has_an_event()
    {
        await SeedAsync();
        var repo = new EventFlowRepository(_db);

        var customers = await repo.SearchCustomersAsync(null, 10, "Admin", onlyWithEvents: true);

        Assert.Equal(2, customers.Count);
        Assert.Contains(customers, c => c.UserId == 1 && c.Events.Count == 1);
        Assert.Contains(customers, c => c.UserId == 2 && c.Events.Count == 1);
    }
}
