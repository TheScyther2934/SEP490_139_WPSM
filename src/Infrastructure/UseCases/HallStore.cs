using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Application.UseCases.Halls;
using Domain.Entities;
using Domain.Services;
using Infrastructure.Persistence;

namespace Infrastructure.UseCases;

/// <summary>A-20: halls and their slots for the Admin, with the event counts that decide what may be removed or turned off.</summary>
public sealed class HallStore(WpsmDbContext db) : IHallStore
{
    public Task<bool> NameTakenAsync(string name, int? exceptHallId, CancellationToken cancellationToken = default)
    {
        var lowered = name.ToLower();
        return db.Halls.AnyAsync(x => x.HallId != exceptHallId && x.Name.ToLower() == lowered, cancellationToken);
    }

    public Task<Hall?> GetHallAsync(int hallId, CancellationToken cancellationToken = default) =>
        db.Halls.Include(x => x.Slots).FirstOrDefaultAsync(x => x.HallId == hallId, cancellationToken);

    public void Add(Hall hall) => db.Halls.Add(hall);

    public void Remove(Slot slot) => db.Slots.Remove(slot);

    public Task<bool> SlotUsedAsync(int slotId, CancellationToken cancellationToken = default) =>
        db.WeddingProjects.AnyAsync(x => x.SlotId == slotId, cancellationToken);

    public async Task<(int Count, string? NearestCode, DateOnly? NearestDate)> UpcomingEventsAsync(int hallId, DateOnly today, CancellationToken cancellationToken = default)
    {
        var upcoming = db.WeddingProjects.AsNoTracking().Where(x => x.HallId == hallId && x.EventDate >= today && x.Status != EventStatus.Cancelled);
        var count = await upcoming.CountAsync(cancellationToken);
        if (count == 0) return (0, null, null);
        var nearest = await upcoming.OrderBy(x => x.EventDate).Select(x => new { x.ProjectCode, x.EventDate }).FirstAsync(cancellationToken);
        return (count, nearest.ProjectCode, nearest.EventDate);
    }

    public async Task<IReadOnlyList<AdminHallView>> GetViewsAsync(int? hallId, DateOnly today, CancellationToken cancellationToken = default) =>
        await db.Halls.AsNoTracking()
            .Where(h => hallId == null || h.HallId == hallId)
            .OrderBy(h => h.Status == Hall.Active ? 0 : 1).ThenBy(h => h.Name)
            .Select(h => new AdminHallView(h.HallId, h.Name, h.MinCapacity, h.MaxCapacity, h.BasePrice, h.Status == Hall.Active,
                h.Slots.OrderBy(s => s.StartTime)
                    .Select(s => new AdminHallSlotView(s.SlotId, s.SlotName, s.StartTime, s.EndTime, s.WeddingProjects.Any())).ToList(),
                h.WeddingProjects.Count(p => p.EventDate >= today && p.Status != EventStatus.Cancelled),
                h.WeddingProjects.Count()))
            .ToListAsync(cancellationToken);
}
