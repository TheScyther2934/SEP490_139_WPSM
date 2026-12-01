using System.Globalization;

namespace Domain.Rules;

/// <summary>
/// A-20 hall management (outside the SRS, Admin only). A hall has a unique name, a guest range, a price that becomes the hall line of
/// contracts signed later, and one or two slots (Lunch, Evening) at the venue's standard times. Slot times are not edited here.
/// A hall is never deleted: it is turned off, and only when no event still to come uses it.
/// </summary>
public static class HallPolicy
{
    public const string Lunch = "Lunch";
    public const string Evening = "Evening";
    public const int NameMaxLength = 100;

    /// <summary>The standard slots of the venue, in the order they are shown.</summary>
    public static readonly IReadOnlyList<(string Name, TimeOnly Start, TimeOnly End)> StandardSlots =
    [
        (Lunch, new TimeOnly(11, 0), new TimeOnly(14, 0)),
        (Evening, new TimeOnly(17, 30), new TimeOnly(21, 30)),
    ];

    private static readonly IReadOnlyDictionary<string, string> SlotNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["lunch"] = Lunch, ["trưa"] = Lunch, ["ca trưa"] = Lunch,
        ["evening"] = Evening, ["tối"] = Evening, ["ca tối"] = Evening,
    };

    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>Checks the hall details and returns the trimmed name.</summary>
    public static string ValidateHall(string? name, int minCapacity, int maxCapacity, decimal price)
    {
        var trimmed = string.Join(' ', (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (trimmed.Length == 0) throw new BusinessRuleException("Trường Tên sảnh là bắt buộc.");
        if (trimmed.Length > NameMaxLength) throw new BusinessRuleException($"Tên sảnh tối đa {NameMaxLength} ký tự.");
        if (minCapacity <= 0) throw new BusinessRuleException("Sức chứa tối thiểu phải lớn hơn 0.");
        if (maxCapacity < minCapacity) throw new BusinessRuleException("Sức chứa tối đa phải lớn hơn hoặc bằng sức chứa tối thiểu.");
        if (price < 0) throw new BusinessRuleException("Giá sảnh không được âm.");
        if (price != decimal.Truncate(price)) throw new BusinessRuleException("Giá sảnh tính theo đồng, không có phần lẻ.");
        return trimmed;
    }

    public static void EnsureNameFree(bool taken)
    {
        if (taken) throw new BusinessRuleException("Tên sảnh đã tồn tại.");
    }

    /// <summary>The slots asked for, stored names (Lunch, Evening), without duplicates. A hall keeps at least one slot.</summary>
    public static IReadOnlyList<string> NormalizeSlots(IEnumerable<string>? slots)
    {
        var result = new List<string>();
        foreach (var slot in slots ?? [])
        {
            if (!SlotNames.TryGetValue((slot ?? "").Trim(), out var stored)) throw new BusinessRuleException($"Ca tiệc '{slot}' không hợp lệ. Chỉ có ca Trưa và ca Tối.");
            if (!result.Contains(stored)) result.Add(stored);
        }
        if (result.Count == 0) throw new BusinessRuleException("Sảnh phải có ít nhất một ca tiệc.");
        return StandardSlots.Select(s => s.Name).Where(result.Contains).ToList();
    }

    public static (TimeOnly Start, TimeOnly End) StandardTime(string slotName)
    {
        var slot = StandardSlots.FirstOrDefault(s => s.Name == slotName);
        if (slot.Name is null) throw new BusinessRuleException($"Ca tiệc '{slotName}' không hợp lệ.");
        return (slot.Start, slot.End);
    }

    public static string SlotLabel(string slotName) => slotName == Lunch ? "Trưa" : slotName == Evening ? "Tối" : slotName;

    /// <summary>A slot that an event has used (even a cancelled one) stays: the event refers to it.</summary>
    public static void EnsureSlotRemovable(string slotName, bool usedByEvents)
    {
        if (usedByEvents)
            throw new BusinessRuleException($"Không bỏ được ca {SlotLabel(slotName)} vì đã có sự kiện đặt ca này. Có thể ngừng hoạt động cả sảnh khi không còn sự kiện sắp tới.");
    }

    /// <summary>A hall still booked for an event to come cannot be turned off; the message names the nearest event.</summary>
    public static void EnsureCanDeactivate(int upcomingEvents, string? nearestCode, DateOnly? nearestDate)
    {
        if (upcomingEvents <= 0) return;
        var nearest = nearestCode is null ? "" : $" Gần nhất: {nearestCode}{(nearestDate is { } d ? $" ngày {d.ToString("dd/MM/yyyy", Vi)}" : "")}.";
        throw new BusinessRuleException($"Không ngừng hoạt động được: sảnh còn {upcomingEvents} sự kiện sắp diễn ra.{nearest}");
    }
}
