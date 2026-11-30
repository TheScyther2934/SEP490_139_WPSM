using Domain.Rules;

namespace Domain.Entities;

public partial class Hall
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";

    /// <summary>A new hall with its slots at the standard times; details already checked (HallPolicy).</summary>
    public static Hall Create(string name, int minCapacity, int maxCapacity, decimal price, IReadOnlyList<string> slots)
    {
        var hall = new Hall { Name = name, MinCapacity = minCapacity, MaxCapacity = maxCapacity, BasePrice = price, Status = Active };
        foreach (var slot in slots) hall.AddSlot(slot);
        return hall;
    }

    /// <summary>The new price only reaches contracts signed later: a signed hall line keeps its own unit price.</summary>
    public void Edit(string name, int minCapacity, int maxCapacity, decimal price)
    {
        Name = name;
        MinCapacity = minCapacity;
        MaxCapacity = maxCapacity;
        BasePrice = price;
    }

    public void SetActive(bool active) => Status = active ? Active : Inactive;

    public Slot AddSlot(string slotName)
    {
        var (start, end) = HallPolicy.StandardTime(slotName);
        var slot = new Slot { Hall = this, SlotName = slotName, StartTime = start, EndTime = end };
        Slots.Add(slot);
        return slot;
    }
}
