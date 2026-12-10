using Application.Persistence;
using Application.UseCases.Resources;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Infrastructure.UseCases;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

/// <summary>
/// Resource allocation (UC-25, UC-26, UC-47, GBR-09): the rules alone first, then the use cases on an in-memory database.
/// Every allocation covers the event's slot on the event day (AllocationSteps.Window); the Manager no longer chooses times.
/// </summary>
public sealed class ResourceAllocationTests
{
    private const int ManagerId = 2;
    private const int OtherManagerId = 4;
    private const int AudioId = 1;
    private const int LightId = 2;

    private readonly WpsmDbContext _db = TestFixtures.NewDb();
    private readonly DateOnly _eventDate = TestFixtures.Today.AddDays(10);

    // ── Rules without a database ────────────────────────────────────────────

    [Fact]
    public void A_request_needs_a_positive_quantity_within_the_total_and_an_end_after_the_start()
    {
        var start = new DateTime(2026, 12, 1, 3, 0, 0, DateTimeKind.Utc);
        Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.ValidateRequest(0, start, start.AddHours(1)));
        Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.ValidateRequest(1, start, start));
        Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.EnsureWithinTotal(11, 10));
        ResourceAllocationPolicy.ValidateRequest(1, start, start.AddHours(1));
        ResourceAllocationPolicy.EnsureWithinTotal(10, 10);
    }

    [Fact]
    public void Capacity_counts_reserved_and_approved_allocations_and_adjacent_ranges_do_not_overlap()
    {
        Assert.Equal(0, ResourceAllocationPolicy.Shortage(10, 6, 4));
        Assert.Equal(3, ResourceAllocationPolicy.Shortage(10, 8, 5));
        Assert.True(ResourceAllocationPolicy.CountsAgainstCapacity("Reserved"));
        Assert.True(ResourceAllocationPolicy.CountsAgainstCapacity("Exception Approved"));
        Assert.False(ResourceAllocationPolicy.CountsAgainstCapacity("PendingException"));
        Assert.False(ResourceAllocationPolicy.CountsAgainstCapacity("Released"));
        var noon = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        Assert.False(ResourceAllocationPolicy.Overlaps(noon.AddHours(-2), noon, noon, noon.AddHours(2)));
        Assert.True(ResourceAllocationPolicy.Overlaps(noon.AddHours(-2), noon.AddMinutes(1), noon, noon.AddHours(2)));
    }

    [Fact]
    public void Notes_to_the_admin_are_required_and_at_most_300_characters()
    {
        Assert.Equal("Xin phép", ResourceAllocationPolicy.ValidateNote("  Xin phép ", "Ghi chú"));
        Assert.Contains("Ghi chú quyết định", Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.ValidateNote(" ", "Ghi chú quyết định")).Message);
        Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.ValidateNote(new string('n', 301), "Ghi chú"));
        Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.EnsureEventOpen("Settled"));
        Assert.Throws<BusinessRuleException>(() => ResourceAllocationPolicy.EnsureEventOpen("Closed"));
        ResourceAllocationPolicy.EnsureEventOpen("Locked");
    }

    [Fact]
    public void An_allocation_is_not_edited_once_released_or_while_the_admin_decides()
    {
        Assert.Throws<BusinessRuleException>(() => new ResourceAllocation { Status = "Released" }.EnsureCanEdit(false));
        Assert.Throws<BusinessRuleException>(() => new ResourceAllocation { Status = "Reserved" }.EnsureCanEdit(true));
        new ResourceAllocation { Status = "Reserved" }.EnsureCanEdit(false);

    }

    [Fact]
    public void The_admin_decides_once_approving_lets_the_allocation_exceed_and_rejecting_frees_it()
    {
        var now = DateTime.UtcNow;
        var approved = new ExceptionRequest { Status = "Pending", Allocation = new ResourceAllocation { Status = "PendingException" } };
        approved.Decide(true, 3, "Cho phép", now);
        Assert.Equal(("Approved", "Exception Approved", true, "Cho phép"),
            (approved.Status, approved.Allocation.Status, approved.Allocation.IsExceptionApproved, approved.Allocation.ExceptionNote));
        Assert.Throws<BusinessRuleException>(() => approved.Decide(false, 3, "Đổi ý", now));

        var rejected = new ExceptionRequest { Status = "Pending", Allocation = new ResourceAllocation { Status = "Reserved" } };
        rejected.Decide(false, 3, "Không được", now);
        Assert.Equal(("Rejected", "Released"), (rejected.Status, rejected.Allocation.Status));
    }

    // ── Use cases on a database ─────────────────────────────────────────────

    private ResourceAllocationStore Store() => new(_db);
    private ResourceRepository Reads() => new(_db);
    private AllocateResource Allocate() => new(Store(), Reads(), new UnitOfWork(_db));
    private UpdateResourceAllocation Update() => new(Store(), Reads(), new UnitOfWork(_db));
    private ReleaseResourceAllocation Release() => new(Store(), new UnitOfWork(_db));
    private RequestResourceException AskAdmin() => new(Store(), Reads(), new UnitOfWork(_db));

    private async Task SeedAsync()
    {
        _db.Users.AddRange(
            TestFixtures.NewUser(1, "Customer", "customer@test.local", "Cô dâu Ánh"),
            TestFixtures.NewUser(ManagerId, "Manager", "manager@test.local", "Quản lý Minh"),
            TestFixtures.NewUser(OtherManagerId, "Manager", "manager4@test.local", "Quản lý Khác"));
        _db.Halls.AddRange(TestFixtures.NewHall(), TestFixtures.NewHall(2, "Sảnh Kim Cương"));
        // Slot 1 is the default (17:30–21:30), slot 2 a lunch slot, slot 3 a slot that ends after midnight, slot 4 the
        // evening slot of the second hall.
        _db.Slots.AddRange(
            TestFixtures.NewSlot(),
            TestFixtures.NewSlot(2, 1, "Lunch", new TimeOnly(9, 0), new TimeOnly(13, 0)),
            TestFixtures.NewSlot(3, 1, "Late", new TimeOnly(22, 0), new TimeOnly(2, 0)),
            TestFixtures.NewSlot(4, 2, "Evening"));
        _db.Resources.AddRange(
            new Resource { ResourceId = AudioId, Name = "Dàn âm thanh JBL", Type = "Audio", TotalQuantity = 10, Status = "Active" },
            new Resource { ResourceId = LightId, Name = "Đèn follow", Type = "Follow Light", TotalQuantity = 4, Status = "Active" });
        _db.WeddingProjects.AddRange(
            TestFixtures.NewProject(14, "WPSM-2026-014", 1, ManagerId, eventDate: _eventDate, status: "Locked", frozen: true),
            TestFixtures.NewProject(15, "WPSM-2026-015", 1, ManagerId, eventDate: _eventDate, status: "Locked", frozen: true),
            TestFixtures.NewProject(16, "WPSM-2026-016", 1, OtherManagerId, eventDate: _eventDate, status: "Locked", frozen: true),
            TestFixtures.NewProject(17, "WPSM-2026-017", 1, ManagerId, eventDate: _eventDate, status: "Settled", frozen: true),
            TestFixtures.NewProject(18, "WPSM-2026-018", 1, ManagerId, slotId: 2, eventDate: _eventDate, status: "Locked", frozen: true),
            TestFixtures.NewProject(19, "WPSM-2026-019", 1, ManagerId, slotId: 3, eventDate: _eventDate, status: "Locked", frozen: true),
            TestFixtures.NewProject(20, "WPSM-2026-020", 1, ManagerId, hallId: 2, slotId: 4, eventDate: _eventDate, status: "Locked", frozen: true),
            TestFixtures.NewProject(21, "WPSM-2026-021", 1, ManagerId, eventDate: _eventDate, status: "Locked", frozen: true));
        await _db.SaveChangesAsync();
    }

    private AllocationCommand At(string project = "WPSM-2026-014", int resourceId = AudioId, int quantity = 4) =>
        new(resourceId, project, quantity);

    [Fact]
    public async Task Allocating_reserves_the_resource_in_the_hall_of_the_event()
    {
        await SeedAsync();

        var result = await Allocate().HandleAsync(ManagerId, At(quantity: 6));

        Assert.Equal(("Reserved", 6, "Đã phân bổ tài nguyên."), (result!.Allocation!.Status, result.Allocation.Quantity, result.Message));
        var saved = await _db.ResourceAllocations.SingleAsync();
        Assert.Equal((14, 1), (saved.ProjectId, saved.HallId));
    }

    [Fact]
    public async Task The_allocation_always_covers_the_event_slot_on_the_event_day()
    {
        await SeedAsync();

        await Allocate().HandleAsync(ManagerId, At(quantity: 6));

        var saved = await _db.ResourceAllocations.SingleAsync();
        Assert.Equal(VietnamTime.ConvertVietnamToUtc(_eventDate, new TimeOnly(17, 30)), saved.StartTime);
        Assert.Equal(VietnamTime.ConvertVietnamToUtc(_eventDate, new TimeOnly(21, 30)), saved.EndTime);
    }

    [Fact]
    public async Task A_slot_that_ends_after_midnight_ends_on_the_next_day()
    {
        await SeedAsync();

        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-019", quantity: 1));

        var saved = await _db.ResourceAllocations.SingleAsync();
        Assert.Equal(VietnamTime.ConvertVietnamToUtc(_eventDate, new TimeOnly(22, 0)), saved.StartTime);
        Assert.Equal(VietnamTime.ConvertVietnamToUtc(_eventDate.AddDays(1), new TimeOnly(2, 0)), saved.EndTime);
    }

    [Fact]
    public async Task An_allocation_over_capacity_returns_the_clashes_and_saves_nothing()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 8));

        var result = await Allocate().HandleAsync(ManagerId, At(quantity: 5));

        Assert.Null(result!.Allocation);
        Assert.Contains("MSG08", result.Message);
        Assert.Equal("WPSM-2026-015", Assert.Single(result.Conflicts).ProjectCode);
        Assert.Single(await _db.ResourceAllocations.ToListAsync());
    }

    [Fact]
    public async Task Events_in_different_slots_on_the_same_day_do_not_clash()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-018", quantity: 2));

        var result = await Allocate().HandleAsync(ManagerId, At(quantity: 2));

        Assert.NotNull(result!.Allocation);
    }

    [Fact]
    public async Task Allocating_checks_the_request_the_event_and_who_operates_it()
    {
        await SeedAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() => Allocate().HandleAsync(ManagerId, At(quantity: 0)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Allocate().HandleAsync(ManagerId, At(quantity: 11)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Allocate().HandleAsync(ManagerId, At(resourceId: 99)));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Allocate().HandleAsync(ManagerId, At("WPSM-2026-017")));
        Assert.Null(await Allocate().HandleAsync(ManagerId, At("WPSM-2026-016")));
        Assert.Empty(await _db.ResourceAllocations.ToListAsync());
    }

    [Fact]
    public async Task Rescheduling_checks_capacity_again_without_counting_the_allocation_itself()
    {
        await SeedAsync();
        var mine = (await Allocate().HandleAsync(ManagerId, At(quantity: 4)))!.Allocation!;
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 4));

        var moved = await Update().HandleAsync(ManagerId, mine.AllocationId, At(quantity: 6));
        var tooMany = await Update().HandleAsync(ManagerId, mine.AllocationId, At(quantity: 7));

        Assert.Equal((6, "Đã cập nhật phân bổ."), (moved!.Allocation!.Quantity, moved.Message));
        Assert.Null(tooMany!.Allocation);
        Assert.Equal(6, (await _db.ResourceAllocations.AsNoTracking().SingleAsync(a => a.AllocationId == mine.AllocationId)).AllocatedQuantity);
        Assert.Null(await Update().HandleAsync(OtherManagerId, mine.AllocationId, At(quantity: 2)));
    }

    [Fact]
    public async Task A_released_allocation_or_one_waiting_for_the_admin_cannot_be_rescheduled()
    {
        await SeedAsync();
        var released = (await Allocate().HandleAsync(ManagerId, At(quantity: 2)))!.Allocation!;
        Assert.True(await Release().HandleAsync(ManagerId, released.AllocationId));
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 8));
        var waiting = (await AskAdmin().HandleAsync(ManagerId, At(quantity: 5), "Cần thêm loa"))!.Allocation!;

        Assert.Contains("giải phóng", (await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Update().HandleAsync(ManagerId, released.AllocationId, At(quantity: 1)))).Message);
        Assert.Contains("chờ Admin", (await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Update().HandleAsync(ManagerId, waiting.AllocationId, At(quantity: 1)))).Message);
        Assert.False(await Release().HandleAsync(OtherManagerId, waiting.AllocationId));
    }

    [Fact]
    public async Task Asking_the_admin_saves_the_allocation_with_a_pending_request_that_does_not_count_against_capacity()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 8));

        var asked = await AskAdmin().HandleAsync(ManagerId, At(quantity: 5), "  Không còn dàn nào khác ");

        Assert.Equal(("Đã gửi yêu cầu ngoại lệ tới Admin.", "Pending"), (asked!.Message, asked.Allocation!.ExceptionStatus));
        var request = await _db.ExceptionRequests.AsNoTracking().FirstAsync(r => r.AllocationId == asked.Allocation.AllocationId);
        Assert.Equal(("EXC-0001", "Không còn dàn nào khác", ManagerId, "ResourceConflict"), (request.RequestCode, request.RequestNote, request.RequestedBy, request.SourceType));
        // The waiting allocation is ignored: 8 + 2 still fits in 10 (another event in the same slot).
        Assert.NotNull((await Allocate().HandleAsync(ManagerId, At("WPSM-2026-021", quantity: 2)))!.Allocation);
    }

    [Fact]
    public async Task Asking_the_admin_needs_a_note_and_a_real_conflict()
    {
        await SeedAsync();

        Assert.Contains("Ghi chú", (await Assert.ThrowsAsync<BusinessRuleException>(() => AskAdmin().HandleAsync(ManagerId, At(quantity: 5), " "))).Message);
        Assert.Contains("phân bổ trực tiếp", (await Assert.ThrowsAsync<BusinessRuleException>(() => AskAdmin().HandleAsync(ManagerId, At(quantity: 5), "Xin"))).Message);
        Assert.Empty(await _db.ExceptionRequests.ToListAsync());
    }

    // ── One allocation per event + resource, and event-scoped reads ──────────

    [Fact]
    public async Task Allocating_the_same_resource_to_the_same_event_twice_returns_the_existing_allocation()
    {
        await SeedAsync();
        var first = (await Allocate().HandleAsync(ManagerId, At(quantity: 2)))!.Allocation!;

        var again = await Allocate().HandleAsync(ManagerId, At(quantity: 1));

        Assert.Null(again!.Allocation);
        Assert.Equal(first.AllocationId, again.Existing!.AllocationId);
        Assert.Contains("đã được phân bổ", again.Message);
        Assert.Single(await _db.ResourceAllocations.ToListAsync());
    }

    [Fact]
    public async Task Releasing_an_allocation_frees_the_event_and_resource_for_a_new_one()
    {
        await SeedAsync();
        var first = (await Allocate().HandleAsync(ManagerId, At(quantity: 2)))!.Allocation!;
        Assert.True(await Release().HandleAsync(ManagerId, first.AllocationId));

        var again = await Allocate().HandleAsync(ManagerId, At(quantity: 2));

        Assert.NotNull(again!.Allocation);
        Assert.Equal(2, await _db.ResourceAllocations.CountAsync());
    }

    [Fact]
    public async Task Updating_an_allocation_to_a_resource_the_event_already_holds_returns_the_existing_one()
    {
        await SeedAsync();
        var audio = (await Allocate().HandleAsync(ManagerId, At(quantity: 2)))!.Allocation!;
        var light = (await Allocate().HandleAsync(ManagerId, At(resourceId: LightId, quantity: 1)))!.Allocation!;

        var moved = await Update().HandleAsync(ManagerId, audio.AllocationId, At(resourceId: LightId, quantity: 1));

        Assert.Null(moved!.Allocation);
        Assert.Equal(light.AllocationId, moved.Existing!.AllocationId);
        Assert.Equal(AudioId, (await _db.ResourceAllocations.AsNoTracking().SingleAsync(a => a.AllocationId == audio.AllocationId)).ResourceId);
    }

    [Fact]
    public async Task The_event_allocations_are_read_only_for_managers_who_operate_the_event()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At(quantity: 2));
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 1));

        var mine = await Reads().GetEventAllocationsAsync(ManagerId, "WPSM-2026-014");

        Assert.Single(mine!);
        Assert.Equal("WPSM-2026-014", mine![0].ProjectCode);
        Assert.Equal("Evening", mine[0].SlotName);
        Assert.Null(await Reads().GetEventAllocationsAsync(OtherManagerId, "WPSM-2026-014"));
    }

    [Fact]
    public async Task The_shared_resource_catalog_is_available_to_allocate_from()
    {
        await SeedAsync();

        var resources = await Reads().GetResourcesAsync();

        Assert.Equal(2, resources.Count);
        Assert.Contains(resources, resource => resource.ResourceId == AudioId && resource.TotalQuantity == 10);
    }

    [Fact]
    public async Task The_project_view_counts_the_active_and_pending_allocations_of_the_event()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 8));
        await AskAdmin().HandleAsync(ManagerId, At(quantity: 5), "Cần thêm loa");

        var projects = new ProjectRepository(_db, new ProjectReadModel(_db));
        var project14 = await projects.GetProjectAsync("WPSM-2026-014");
        var project15 = await projects.GetProjectAsync("WPSM-2026-015");

        Assert.Equal(1, project14!.ResourceCount);
        Assert.Equal(1, project14.PendingResourceCount);
        Assert.Equal(1, project15!.ResourceCount);
        Assert.Equal(0, project15.PendingResourceCount);
    }

    // ── Calendar read model: per-slot display and peak capacity ─────────────

    private async Task<ResourceDayUsageView> DayAsync()
    {
        var calendar = await Reads().GetCalendarAsync(ManagerId, _eventDate, _eventDate, null, null);
        return calendar.Lanes.Single(lane => lane.ResourceId == AudioId).Usages.Single(usage => usage.Date == _eventDate);
    }

    [Fact]
    public async Task The_calendar_splits_a_day_by_slot_and_does_not_sum_non_overlapping_slots()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-018", quantity: 2)); // lunch slot
        await Allocate().HandleAsync(ManagerId, At(quantity: 2)); // evening slot, same pool, different time

        var day = await DayAsync();

        Assert.Equal(4, day.ReservedQuantity); // the day total is informational only
        Assert.Equal(2, day.PeakQuantity); // never more than 2 held at the same instant
        Assert.False(day.HasConflict);
        Assert.Equal(2, day.Slots.Count);
        Assert.Equal(2, day.Slots.Single(slot => slot.SlotName == "Lunch").PeakQuantity);
        Assert.Equal(2, day.Slots.Single(slot => slot.SlotName == "Evening").PeakQuantity);
    }

    [Fact]
    public async Task The_calendar_shows_a_pending_exception_as_pending_and_not_as_held()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-015", quantity: 8));
        var waiting = await AskAdmin().HandleAsync(ManagerId, At(quantity: 5), "Cần thêm loa");

        var day = await DayAsync();

        Assert.Equal("Pending", waiting!.Allocation!.ExceptionStatus);
        Assert.Equal(8, day.ReservedQuantity);
        Assert.Equal(8, day.PeakQuantity);
        Assert.Equal(5, day.PendingQuantity);
        Assert.False(day.HasConflict);
        var slot = day.Slots.Single();
        Assert.Equal(8, slot.PeakQuantity);
        Assert.Equal(5, slot.PendingQuantity);
    }

    [Fact]
    public async Task The_calendar_marks_a_day_red_only_when_the_concurrent_peak_exceeds_the_total()
    {
        await SeedAsync();
        var start = VietnamTime.ConvertVietnamToUtc(_eventDate, new TimeOnly(17, 30));
        var end = VietnamTime.ConvertVietnamToUtc(_eventDate, new TimeOnly(21, 30));
        _db.ResourceAllocations.AddRange(
            new ResourceAllocation { ResourceId = AudioId, HallId = 1, ProjectId = 14, StartTime = start, EndTime = end, AllocatedQuantity = 6, Status = "Reserved" },
            new ResourceAllocation { ResourceId = AudioId, HallId = 1, ProjectId = 15, StartTime = start, EndTime = end, AllocatedQuantity = 6, Status = "Reserved" });
        await _db.SaveChangesAsync();

        var day = await DayAsync();

        Assert.True(day.HasConflict);
        Assert.Equal(12, day.PeakQuantity);
        Assert.True(day.Slots.Single().HasConflict);
    }

    [Fact]
    public async Task The_resource_grid_stays_venue_wide_when_the_calendar_is_filtered_by_hall()
    {
        await SeedAsync();
        await Allocate().HandleAsync(ManagerId, At(quantity: 2)); // Sảnh Hoàng Gia
        await Allocate().HandleAsync(ManagerId, At("WPSM-2026-020", quantity: 1)); // Sảnh Kim Cương, same slot

        var calendar = await Reads().GetCalendarAsync(ManagerId, _eventDate, _eventDate, 1, null);
        var day = calendar.Lanes.Single(lane => lane.ResourceId == AudioId).Usages.Single(usage => usage.Date == _eventDate);

        // The hall filter narrows the hall grid only; the shared pool still counts both halls.
        Assert.DoesNotContain(calendar.Bookings, booking => booking.ProjectCode == "WPSM-2026-020");
        Assert.Contains(calendar.Bookings, booking => booking.ProjectCode == "WPSM-2026-014");
        Assert.Equal(2, calendar.Allocations.Count);
        Assert.Equal(3, day.PeakQuantity);
    }
}
