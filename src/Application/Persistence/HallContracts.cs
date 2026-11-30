namespace Application.Persistence;

/// <summary>A-20: a hall as the Admin manages it. UpcomingEvents blocks turning it off; TotalEvents counts every event that used it.</summary>
public sealed record AdminHallView(
    int Id,
    string Name,
    int MinCapacity,
    int MaxCapacity,
    decimal BasePrice,
    bool Active,
    IReadOnlyList<AdminHallSlotView> Slots,
    int UpcomingEvents,
    int TotalEvents);

/// <summary>Used: an event (even cancelled) refers to the slot, so it cannot be removed.</summary>
public sealed record AdminHallSlotView(int Id, string SlotName, TimeOnly StartTime, TimeOnly EndTime, bool Used);

/// <summary>Slots: "Lunch" and/or "Evening" (Vietnamese names accepted), always at the standard times.</summary>
public sealed record HallCommand(string Name, int MinCapacity, int MaxCapacity, decimal BasePrice, IReadOnlyList<string> Slots);
