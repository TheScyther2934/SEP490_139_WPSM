using Domain.Services;

namespace Domain.Rules;

/// <summary>
/// Service combos (outside the SRS, decided with the team on 2026-12-02): shared by every hall, one per contract, suggested by hall size.
/// Lines have a fixed quantity or a quantity per table; tables follow the hall capacity at 10 guests a table. Pure functions.
/// </summary>
public static class PackagePolicy
{
    public const int GuestsPerTable = 10;
    public const int MaxQuantity = 1000;

    /// <summary>Tables a hall can hold: its minimum guests rounded up, its maximum rounded down, 10 guests a table.</summary>
    public static (int Min, int Max) TableRange(int minCapacity, int maxCapacity)
    {
        var min = Math.Max(1, (minCapacity + GuestsPerTable - 1) / GuestsPerTable);
        return (min, Math.Max(min, maxCapacity / GuestsPerTable));
    }

    public static void EnsureTableCount(int? tableCount, int minCapacity, int maxCapacity, string hallName)
    {
        var (min, max) = TableRange(minCapacity, maxCapacity);
        if (tableCount is not { } tables || tables < min || tables > max)
            throw new BusinessRuleException($"Số bàn của {hallName} phải từ {min} đến {max} bàn ({GuestsPerTable} khách một bàn).");
    }

    /// <summary>The quantity of a combo line for an event: fixed, or per table.</summary>
    public static int QuantityFor(int quantity, bool perTable, int tableCount) => perTable ? quantity * tableCount : quantity;

    /// <summary>
    /// The combo suggested for a hall: the one with the largest threshold the hall reaches (its maximum guests), lowest sort order on a tie.
    /// Null when no active combo applies.
    /// </summary>
    public static int? Suggest(IEnumerable<(int PackageId, int SuggestedFromGuests, int SortOrder)> activeCombos, int hallMaxCapacity) =>
        activeCombos.Where(c => c.SuggestedFromGuests <= hallMaxCapacity)
            .OrderByDescending(c => c.SuggestedFromGuests).ThenBy(c => c.SortOrder).Select(c => (int?)c.PackageId).FirstOrDefault();

    /// <summary>
    /// Name 1–100, description up to 300 (null when blank), threshold 0–5000 guests, order 0–999; 1–1000 per line, each service once;
    /// an active combo has a service.
    /// </summary>
    public static (string Name, string? Description, IReadOnlyList<(int CatalogItemId, int Quantity, bool PerTable)> Items) Validate(
        string? name, string? description, int suggestedFromGuests, int sortOrder, bool active, IReadOnlyList<(int CatalogItemId, int Quantity, bool PerTable)> items)
    {
        var cleanName = (name ?? "").Trim();
        if (cleanName.Length is < 1 or > 100) throw new BusinessRuleException("Tên combo bắt buộc, tối đa 100 ký tự.");
        var text = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (text is { Length: > 300 }) throw new BusinessRuleException("Mô tả combo tối đa 300 ký tự.");
        if (suggestedFromGuests is < 0 or > 5000) throw new BusinessRuleException("Số khách gợi ý phải từ 0 đến 5000.");
        if (sortOrder is < 0 or > 999) throw new BusinessRuleException("Thứ tự hiển thị phải từ 0 đến 999.");
        if (items.Any(i => i.Quantity is < 1 or > MaxQuantity)) throw new BusinessRuleException($"Số lượng mỗi dịch vụ trong combo phải từ 1 đến {MaxQuantity}.");
        if (items.Select(i => i.CatalogItemId).Distinct().Count() != items.Count) throw new BusinessRuleException("Mỗi dịch vụ chỉ có một dòng trong combo.");
        if (active && items.Count == 0) throw new BusinessRuleException("Combo đang dùng phải có ít nhất một dịch vụ.");
        return (cleanName, text, items);
    }

    public static void EnsureNameFree(bool taken)
    {
        if (taken) throw new BusinessRuleException("Tên combo đã tồn tại.");
    }

    /// <summary>A combo can be signed while it is on.</summary>
    public static void EnsureOffered(bool found, bool active)
    {
        if (!found) throw new BusinessRuleException("Không tìm thấy combo đã chọn.");
        if (!active) throw new BusinessRuleException("Combo này đã ngừng áp dụng. Hãy chọn combo khác.");
    }
}
