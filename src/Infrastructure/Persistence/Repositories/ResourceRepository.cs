using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using static Infrastructure.Persistence.Repositories.OperationsSupport;

namespace Infrastructure.Persistence.Repositories;

/// <summary>
/// Reads of UC-25, UC-26 (calendar, one allocation, its conflicts). Allocating, rescheduling, releasing and asking for an exception
/// are use cases (Application/UseCases/Resources); the capacity rule is ResourceAllocationPolicy (GBR-09).
/// </summary>
public sealed class ResourceRepository(WpsmDbContext db) : IResourceRepository
{
    public async Task<OpResourceCalendarView> GetCalendarAsync(int managerId, DateOnly from, DateOnly to, int? hallId, string? type, CancellationToken cancellationToken = default)
    {
        if (to < from) (from, to) = (to, from);
        if (to.DayNumber - from.DayNumber > 62) to = from.AddDays(62);
        var resources = await db.Resources.AsNoTracking().Where(x => type == null || type == "" || x.Type == type).OrderBy(x => x.Type).ThenBy(x => x.Name)
            .Select(x => new ResourceView(x.ResourceId, x.Name, x.Type, x.TotalQuantity, x.Status, x.StatusNote)).ToListAsync(cancellationToken);
        // The hall filter narrows only the hall grid (Lưới 1). The shared-resource grid (Lưới 2) always counts every hall:
        // the pool is shared by all halls, so a hall-filtered pool would look free while another hall already holds it.
        var bookings = await db.WeddingProjects.AsNoTracking().Where(x => x.EventDate >= from && x.EventDate <= to && x.Status != "Closed" && (hallId == null || x.HallId == hallId))
            .OrderBy(x => x.EventDate).ThenBy(x => x.Slot.StartTime)
            .Select(x => new HallBookingView(x.ProjectCode, x.Customer.FullName, x.HallId, x.Hall.Name, x.SlotId, x.Slot.SlotName, x.EventDate, x.Status,
                (x.ManagerId == managerId || x.ProjectManagers.Any(pm => pm.ManagerId == managerId && pm.RemovedAt == null))))
            .ToListAsync(cancellationToken);
        var start = VnToUtc(from, TimeOnly.MinValue);
        var end = VnToUtc(to.AddDays(1), TimeOnly.MinValue);
        var resourceIds = resources.Select(x => x.ResourceId).ToArray();
        var allocations = await Project(db.ResourceAllocations.AsNoTracking()
            .Where(x => x.StartTime < end && x.EndTime > start && x.Status != "Released" && resourceIds.Contains(x.ResourceId))
            .OrderBy(x => x.StartTime), managerId).ToListAsync(cancellationToken);
        return new OpResourceCalendarView(resources, bookings, allocations, BuildLanes(resources, allocations, from, to));
    }

    /// <summary>The event's active allocations, or null when the caller does not operate the event (GBR-12).</summary>
    public async Task<IReadOnlyList<AllocationView>?> GetEventAllocationsAsync(int managerId, string projectCode, CancellationToken cancellationToken = default)
    {
        var operates = await db.WeddingProjects.AsNoTracking().AnyAsync(x => x.ProjectCode == projectCode
            && (x.ManagerId == managerId || x.ProjectManagers.Any(pm => pm.ManagerId == managerId && pm.RemovedAt == null)), cancellationToken);
        if (!operates) return null;
        return await Project(db.ResourceAllocations.AsNoTracking()
            .Where(x => x.Project.ProjectCode == projectCode && x.Status != ResourceAllocationPolicy.Released)
            .OrderBy(x => x.Resource.Type).ThenBy(x => x.Resource.Name), managerId).ToListAsync(cancellationToken);
    }

    /// <summary>The shared resource catalog a Manager can allocate from (M-21 allocation dialog).</summary>
    public async Task<IReadOnlyList<ResourceView>> GetResourcesAsync(CancellationToken cancellationToken = default) =>
        await db.Resources.AsNoTracking().OrderBy(x => x.Type).ThenBy(x => x.Name)
            .Select(x => new ResourceView(x.ResourceId, x.Name, x.Type, x.TotalQuantity, x.Status, x.StatusNote)).ToListAsync(cancellationToken);

    /// <summary>One cell per resource per day (M-21 resource grid), broken down by slot: the capacity rule is per instant
    /// (GBR-09), so a day is over capacity only when the peak held at the same time exceeds the total — two non-overlapping
    /// slots sharing the pool are not a conflict. A request waiting for the Admin is shown as pending, not as held.</summary>
    private static IReadOnlyList<ResourceLaneView> BuildLanes(IReadOnlyList<ResourceView> resources, IReadOnlyList<AllocationView> allocations, DateOnly from, DateOnly to)
    {
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToList();
        return resources.Select(resource =>
        {
            var usages = days.Select(day =>
            {
                var dayStart = VnToUtc(day, TimeOnly.MinValue);
                var dayEnd = VnToUtc(day.AddDays(1), TimeOnly.MinValue);
                var dayAllocations = allocations.Where(a => a.ResourceId == resource.ResourceId && ResourceAllocationPolicy.Overlaps(dayStart, dayEnd, a.StartTime, a.EndTime)).ToList();
                var dayPending = dayAllocations.Where(IsPending).ToList();
                var dayCommitted = dayAllocations.Where(IsCommitted).ToList();
                var reserved = dayCommitted.Where(a => a.Status == ResourceAllocationPolicy.Reserved).Sum(a => a.Quantity);
                var approved = dayCommitted.Where(a => a.Status == ResourceAllocationPolicy.ExceptionApproved).Sum(a => a.Quantity);
                var pending = dayPending.Sum(a => a.Quantity);
                var peak = Peak(dayCommitted);
                var slots = dayAllocations.GroupBy(SlotNameOf).OrderBy(group => SlotRank(group.Key)).ThenBy(group => group.Key)
                    .Select(group =>
                    {
                        var slotPending = group.Where(IsPending).ToList();
                        var slotCommitted = group.Where(IsCommitted).ToList();
                        var slotReserved = slotCommitted.Where(a => a.Status == ResourceAllocationPolicy.Reserved).Sum(a => a.Quantity);
                        var slotApproved = slotCommitted.Where(a => a.Status == ResourceAllocationPolicy.ExceptionApproved).Sum(a => a.Quantity);
                        var slotPeak = Peak(slotCommitted);
                        return new ResourceSlotUsageView(group.Key, slotReserved, slotApproved, slotPending.Sum(a => a.Quantity), slotPeak,
                            ResourceAllocationPolicy.IsOverCapacity(slotPeak, resource.TotalQuantity));
                    }).ToList();
                return new ResourceDayUsageView(day, reserved, approved, pending, peak,
                    ResourceAllocationPolicy.IsOverCapacity(peak, resource.TotalQuantity), dayAllocations, slots);
            }).ToList();
            return new ResourceLaneView(resource.ResourceId, resource.Name, resource.Type, resource.TotalQuantity, usages);
        }).ToList();
    }

    /// <summary>A request waiting for the Admin is stored as Reserved + a Pending exception request (the model's other shape is
    /// the PendingException status); either way it is pending and does not count as held.</summary>
    private static bool IsPending(AllocationView allocation) =>
        allocation.Status == ResourceAllocationPolicy.PendingException
        || (allocation.Status == ResourceAllocationPolicy.Reserved && allocation.ExceptionStatus == ExceptionRequest.Pending);

    private static bool IsCommitted(AllocationView allocation) =>
        !IsPending(allocation) && ResourceAllocationPolicy.CountsAgainstCapacity(allocation.Status);

    /// <summary>The highest quantity held at the same instant; end edges are applied before start edges, so adjacent windows
    /// (a lunch slot ending when the evening slot starts) do not count together.</summary>
    private static int Peak(IReadOnlyList<AllocationView> allocations)
    {
        var edges = allocations.SelectMany(a => new[] { (At: a.StartTime, Delta: a.Quantity), (At: a.EndTime, Delta: -a.Quantity) })
            .OrderBy(edge => edge.At).ThenBy(edge => edge.Delta);
        var current = 0;
        var peak = 0;
        foreach (var edge in edges)
        {
            current += edge.Delta;
            if (current > peak) peak = current;
        }
        return peak;
    }

    private static string SlotNameOf(AllocationView allocation) =>
        string.IsNullOrWhiteSpace(allocation.SlotName) ? "Khác" : allocation.SlotName;

    private static int SlotRank(string slotName) => slotName switch
    {
        "Lunch" => 0,
        "Evening" => 1,
        _ => 2
    };

    public async Task<AllocationResult?> GetConflictAsync(int managerId, int allocationId, CancellationToken cancellationToken = default)
    {
        var view = await GetAllocationAsync(managerId, allocationId, cancellationToken);
        if (view is null) return null;
        var resource = await db.Resources.AsNoTracking().FirstAsync(x => x.ResourceId == view.ResourceId, cancellationToken);
        var conflicts = await ConflictsAsync(resource, view.StartTime, view.EndTime, view.Quantity, allocationId, cancellationToken);
        return new AllocationResult(view, conflicts.Count == 0 ? "Không còn xung đột." : null, ToView(resource), conflicts);
    }

    private async Task<List<ConflictView>> ConflictsAsync(Resource resource, DateTime startUtc, DateTime endUtc, int quantity, int? excludeId, CancellationToken cancellationToken)
    {
        var start = startUtc.ToUniversalTime();
        var end = endUtc.ToUniversalTime();
        var overlapping = await db.ResourceAllocations.AsNoTracking()
            .Where(x => x.ResourceId == resource.ResourceId && x.AllocationId != excludeId && x.StartTime < end && x.EndTime > start
                && (x.Status == "Reserved" || x.Status == "Exception Approved")
                && !db.ExceptionRequests.Any(e => e.AllocationId == x.AllocationId && e.Status != "Approved"))
            .Select(x => new ConflictView(x.Project.ProjectCode, x.StartTime, x.EndTime, x.AllocatedQuantity)).ToListAsync(cancellationToken);
        return ResourceAllocationPolicy.Shortage(resource.TotalQuantity, overlapping.Sum(x => x.Quantity), quantity) > 0
            ? overlapping.Select(x => x with { StartTime = Utc(x.StartTime), EndTime = Utc(x.EndTime) }).ToList()
            : [];
    }

    private static ResourceView ToView(Resource x) => new(x.ResourceId, x.Name, x.Type, x.TotalQuantity, x.Status, x.StatusNote);

    public Task<AllocationView?> GetAllocationAsync(int managerId, int allocationId, CancellationToken cancellationToken = default) =>
        Project(db.ResourceAllocations.AsNoTracking().Where(x => x.AllocationId == allocationId && (x.Project.ManagerId == managerId || x.Project.ProjectManagers.Any(pm => pm.ManagerId == managerId && pm.RemovedAt == null))), managerId)
            .FirstOrDefaultAsync(cancellationToken);

    private IQueryable<AllocationView> Project(IQueryable<ResourceAllocation> query, int managerId) =>
        query.Select(x => new AllocationView(x.AllocationId, x.ResourceId, x.Resource.Name, x.Resource.Type,
            x.Project.ProjectCode, x.Hall.Name, DateTime.SpecifyKind(x.StartTime, DateTimeKind.Utc), DateTime.SpecifyKind(x.EndTime, DateTimeKind.Utc),
            x.AllocatedQuantity, x.Status,
            db.ExceptionRequests.Where(e => e.AllocationId == x.AllocationId).OrderByDescending(e => e.CreatedAt).Select(e => e.Status).FirstOrDefault(),
            (x.Project.ManagerId == managerId || x.Project.ProjectManagers.Any(pm => pm.ManagerId == managerId && pm.RemovedAt == null)),
            x.Project.Customer.FullName, x.Project.Slot.SlotName));
}
