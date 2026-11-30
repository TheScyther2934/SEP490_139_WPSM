using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Halls;

/// <summary>Data access for A-20 hall management; implemented in Infrastructure. Halls come back tracked with their slots.</summary>
public interface IHallStore
{
    /// <summary>True when another hall has this name (case and spacing ignored).</summary>
    Task<bool> NameTakenAsync(string name, int? exceptHallId, CancellationToken cancellationToken = default);
    Task<Hall?> GetHallAsync(int hallId, CancellationToken cancellationToken = default);
    void Add(Hall hall);
    void Remove(Slot slot);
    /// <summary>True when an event, cancelled or not, refers to the slot.</summary>
    Task<bool> SlotUsedAsync(int slotId, CancellationToken cancellationToken = default);
    /// <summary>Events not cancelled on <paramref name="today"/> or later in this hall, and the nearest one.</summary>
    Task<(int Count, string? NearestCode, DateOnly? NearestDate)> UpcomingEventsAsync(int hallId, DateOnly today, CancellationToken cancellationToken = default);
    /// <summary>Every hall (or one), active or not, with slots and event counts.</summary>
    Task<IReadOnlyList<AdminHallView>> GetViewsAsync(int? hallId, DateOnly today, CancellationToken cancellationToken = default);
}

/// <summary>Use case (A-20): every hall for the Admin, including the ones turned off.</summary>
public sealed class ListHalls(IHallStore store)
{
    public Task<IReadOnlyList<AdminHallView>> HandleAsync(CancellationToken cancellationToken = default) =>
        store.GetViewsAsync(null, VietnamTime.GetVietnamToday(), cancellationToken);
}

/// <summary>Use case (A-20): the Admin adds a hall with its slots at the standard times. It is offered for new contracts at once.</summary>
public sealed class AddHall(IHallStore store, IUnitOfWork unitOfWork)
{
    public async Task<AdminHallView> HandleAsync(HallCommand command, CancellationToken cancellationToken = default)
    {
        var name = HallPolicy.ValidateHall(command.Name, command.MinCapacity, command.MaxCapacity, command.BasePrice);
        var slots = HallPolicy.NormalizeSlots(command.Slots);
        HallPolicy.EnsureNameFree(await store.NameTakenAsync(name, null, cancellationToken));
        var hall = Hall.Create(name, command.MinCapacity, command.MaxCapacity, command.BasePrice, slots);
        store.Add(hall);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await store.GetViewsAsync(hall.HallId, VietnamTime.GetVietnamToday(), cancellationToken)).Single();
    }
}

/// <summary>
/// Use case (A-20): the Admin edits a hall. A new price reaches contracts signed later only. Slots: a missing one is added at the
/// standard time, a removed one must never have been booked. Returns null when the hall is not found.
/// </summary>
public sealed class UpdateHall(IHallStore store, IUnitOfWork unitOfWork)
{
    public async Task<AdminHallView?> HandleAsync(int hallId, HallCommand command, CancellationToken cancellationToken = default)
    {
        var hall = await store.GetHallAsync(hallId, cancellationToken);
        if (hall is null) return null;
        var name = HallPolicy.ValidateHall(command.Name, command.MinCapacity, command.MaxCapacity, command.BasePrice);
        var wanted = HallPolicy.NormalizeSlots(command.Slots);
        HallPolicy.EnsureNameFree(await store.NameTakenAsync(name, hallId, cancellationToken));
        hall.Edit(name, command.MinCapacity, command.MaxCapacity, command.BasePrice);

        foreach (var slot in hall.Slots.Where(s => !wanted.Contains(s.SlotName)).ToList())
        {
            HallPolicy.EnsureSlotRemovable(slot.SlotName, await store.SlotUsedAsync(slot.SlotId, cancellationToken));
            hall.Slots.Remove(slot);
            store.Remove(slot);
        }
        foreach (var slotName in wanted.Where(n => hall.Slots.All(s => s.SlotName != n)))
            hall.AddSlot(slotName);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await store.GetViewsAsync(hallId, VietnamTime.GetVietnamToday(), cancellationToken)).Single();
    }
}

/// <summary>
/// Use case (A-20): the Admin turns a hall off (no longer offered for new contracts) or on again. Turning off is refused while an
/// event still to come is booked in the hall. Past events keep their hall. Returns null when the hall is not found.
/// </summary>
public sealed class SetHallStatus(IHallStore store, IUnitOfWork unitOfWork)
{
    public async Task<AdminHallView?> HandleAsync(int hallId, bool active, CancellationToken cancellationToken = default)
    {
        var hall = await store.GetHallAsync(hallId, cancellationToken);
        if (hall is null) return null;
        var today = VietnamTime.GetVietnamToday();
        if (!active)
        {
            var (count, nearestCode, nearestDate) = await store.UpcomingEventsAsync(hallId, today, cancellationToken);
            HallPolicy.EnsureCanDeactivate(count, nearestCode, nearestDate);
        }
        hall.SetActive(active);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await store.GetViewsAsync(hallId, today, cancellationToken)).Single();
    }
}
