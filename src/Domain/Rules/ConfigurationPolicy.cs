using Domain.Services;

namespace Domain.Rules;

/// <summary>
/// The service categories (A-22). They live in the ServiceCategories table; this class holds the list in force for the rules and the
/// read models (loaded at start and after each Admin change, one API instance). Codes are stored in English (L-10), names are shown.
/// "Hall" is a system category: the hall rent line depends on it, so it can be neither renamed nor turned off.
/// </summary>
public static class ServiceCategories
{
    public const string Hall = "Hall";

    public sealed record Entry(string Code, string DisplayName, bool Active, int SortOrder = 0);

    /// <summary>The twelve categories created by the migration; used until the table is loaded.</summary>
    public static readonly IReadOnlyList<Entry> Defaults =
    [
        new("Hall", "Sảnh", true, 1), new("Catering", "Ẩm thực", true, 2), new("Decor", "Trang trí", true, 3), new("MC", "MC", true, 4),
        new("AV", "Âm thanh & ánh sáng", true, 5), new("Photo/Video", "Quay chụp", true, 6), new("Attire", "Trang phục", true, 7),
        new("Makeup", "Trang điểm", true, 8), new("Transport", "Vận chuyển", true, 9), new("Ceremony", "Bê lễ", true, 10),
        new("Performance", "Văn nghệ", true, 11), new("Furniture", "Nội thất", true, 12)
    ];

    // Older names still sent by screens and scripts.
    private static readonly IReadOnlyDictionary<string, string> Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["sảnh tiệc"] = "Hall", ["cuisine"] = "Catering", ["âm thanh ánh sáng"] = "AV", ["media"] = "Photo/Video",
        ["costume"] = "Attire", ["lễ vật"] = "Ceremony"
    };

    private static IReadOnlyList<Entry> _current = Defaults;

    public static IReadOnlyList<Entry> Current => _current;

    /// <summary>Replaces the list in force (whole list at once, so readers never see half of it).</summary>
    public static void Use(IEnumerable<Entry> entries)
    {
        var list = entries.ToList();
        if (list.Count > 0) _current = list;
    }

    private static Entry? Find(string? category)
    {
        var text = (category ?? "").Trim();
        if (text.Length == 0) return null;
        var entry = _current.FirstOrDefault(e => string.Equals(e.Code, text, StringComparison.OrdinalIgnoreCase)
            || string.Equals(e.DisplayName, text, StringComparison.OrdinalIgnoreCase));
        return entry ?? (Aliases.TryGetValue(text, out var code) ? _current.FirstOrDefault(e => e.Code == code) : null);
    }

    /// <summary>The stored code of a category given by code or by name (active or not: reading old data).</summary>
    public static string Normalize(string? category) => Find(category)?.Code ?? throw new BusinessRuleException("Danh mục dịch vụ không hợp lệ.");

    /// <summary>The stored code of a category a service may be put in now: it must be active.</summary>
    public static string NormalizeActive(string? category)
    {
        var entry = Find(category) ?? throw new BusinessRuleException("Danh mục dịch vụ không hợp lệ.");
        if (!entry.Active) throw new BusinessRuleException($"Danh mục {entry.DisplayName} đã ngừng dùng.");
        return entry.Code;
    }

    public static string Display(string category) => _current.FirstOrDefault(e => e.Code == category)?.DisplayName ?? category;
}

/// <summary>Rules of the category list itself (A-22). Pure functions.</summary>
public static class CategoryPolicy
{
    /// <summary>Code: English, starts with a letter, 2–30 letters, digits, spaces or "/", "&amp;", "-". Name 1–50 characters.</summary>
    public static (string Code, string Name) Validate(string? code, string? name)
    {
        var cleanCode = (code ?? "").Trim();
        var cleanName = (name ?? "").Trim();
        if (cleanCode.Length is < 2 or > 30 || !char.IsAsciiLetter(cleanCode[0]) || cleanCode.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is ' ' or '/' or '&' or '-')))
            throw new BusinessRuleException("Mã danh mục viết tiếng Anh không dấu, 2–30 ký tự, bắt đầu bằng chữ cái (ví dụ Flowers, Photo/Video).");
        if (cleanName.Length is < 1 or > 50) throw new BusinessRuleException("Tên danh mục bắt buộc, tối đa 50 ký tự.");
        return (cleanCode, cleanName);
    }

    public static string ValidateName(string? name)
    {
        var cleanName = (name ?? "").Trim();
        if (cleanName.Length is < 1 or > 50) throw new BusinessRuleException("Tên danh mục bắt buộc, tối đa 50 ký tự.");
        return cleanName;
    }

    public static void EnsureFree(bool codeTaken, bool nameTaken)
    {
        if (codeTaken) throw new BusinessRuleException("Mã danh mục đã tồn tại.");
        if (nameTaken) throw new BusinessRuleException("Tên danh mục đã tồn tại.");
    }

    /// <summary>The Hall category is fixed; a category with active services cannot be turned off.</summary>
    public static void EnsureCanChange(bool isSystem, bool renamed, bool turnedOff, int activeServices)
    {
        if (isSystem && (renamed || turnedOff)) throw new BusinessRuleException("Danh mục Sảnh là danh mục hệ thống (tiền thuê sảnh dựa vào nó): không đổi tên hay ngừng dùng.");
        if (turnedOff && activeServices > 0)
            throw new BusinessRuleException($"Danh mục còn {activeServices} dịch vụ đang dùng. Hãy chuyển hoặc ngừng các dịch vụ đó trước.");
    }
}

/// <summary>Admin configuration rules (UC-37, UC-38, UC-39, GBR-14): catalog, price frames, event policy, hotline. Pure functions.</summary>
public static class ConfigurationPolicy
{
    /// <summary>Name 1–100 characters, unit 1–20, price above 0. Returns name and unit trimmed.</summary>
    public static (string Name, string Unit) ValidateCatalogItem(string? name, string? unit, decimal price)
    {
        var cleanName = (name ?? "").Trim();
        var cleanUnit = (unit ?? "").Trim();
        if (cleanName.Length is < 1 or > 100 || cleanUnit.Length is < 1 or > 20 || price <= 0)
            throw new BusinessRuleException("Tên, đơn vị hoặc đơn giá Catalog không hợp lệ.");
        return (cleanName, cleanUnit);
    }

    public static void EnsureNameFree(bool taken)
    {
        if (taken) throw new BusinessRuleException("Tên dịch vụ đã tồn tại trong nhóm này.");
    }

    /// <summary>A price frame takes effect today or later; min not negative and not above max. Returns the effective date.</summary>
    public static DateOnly ValidatePriceFrame(decimal min, decimal max, DateOnly? effectiveFrom, DateOnly todayVn)
    {
        if (min < 0 || max < min) throw new BusinessRuleException("Giá tối thiểu phải không âm và không vượt giá tối đa.");
        var effective = effectiveFrom ?? todayVn;
        if (effective < todayVn) throw new BusinessRuleException("Ngày hiệu lực không được ở trong quá khứ.");
        return effective;
    }

    /// <summary>The first price frame of a new service: 20% below and 20% above its default price.</summary>
    public static (decimal Min, decimal Max) InitialFrame(decimal defaultPrice) =>
        (decimal.Round(defaultPrice * 0.8m, 2), decimal.Round(defaultPrice * 1.2m, 2));

    /// <summary>
    /// A new default price below the floor becomes the floor, above the ceiling becomes the ceiling; inside, the frame stays.
    /// The frame only ever widens, so service lines already inside it stay valid.
    /// </summary>
    public static (decimal Min, decimal Max) WidenToInclude(decimal min, decimal max, decimal defaultPrice) =>
        (Math.Min(min, defaultPrice), Math.Max(max, defaultPrice));

    /// <summary>A price frame set on the price frame screen must contain the default price of its service.</summary>
    public static void EnsureFrameContainsDefaultPrice(decimal min, decimal max, decimal defaultPrice)
    {
        if (defaultPrice < min || defaultPrice > max)
            throw new BusinessRuleException(
                $"Khung giá phải chứa giá mặc định của dịch vụ ({EventStageRules.Vnd(defaultPrice)}). Hãy sửa giá mặc định ở Danh mục dịch vụ trước nếu muốn đổi khung.");
    }

    /// <summary>
    /// The event policy must stay coherent: the value after the largest decrease stays above the deposit, the lock comes after the
    /// supplier deadline and before the earliest signing day. Returns the effective date.
    /// </summary>
    public static DateOnly ValidateEventPolicy(EventPolicy p, DateOnly? effectiveFrom, DateOnly todayVn)
    {
        var effective = effectiveFrom ?? todayVn;
        if (effective < todayVn) throw new BusinessRuleException("Ngày hiệu lực không được ở trong quá khứ.");
        if (p.DepositRatio is <= 0 or > 100 || p.MaxDecreaseRatio is < 0 or >= 100)
            throw new BusinessRuleException("Tỷ lệ đặt cọc phải trong khoảng 1–100%, mức giảm tối đa trong khoảng 0–99%.");
        if (100 - p.MaxDecreaseRatio < p.DepositRatio)
            throw new BusinessRuleException("Mức giảm tối đa quá lớn: giá trị sau khi giảm phải luôn lớn hơn tiền đặt cọc.");
        if (p.BookingMinDays < 1 || p.BookingMaxDays < p.BookingMinDays || p.BookingMaxDays > 365)
            throw new BusinessRuleException("Khoảng ngày ký hợp đồng không hợp lệ (tối thiểu ≥ 1, tối đa ≥ tối thiểu và ≤ 365).");
        if (p.SupplierDeadlineDays < 1 || p.LockDays < p.SupplierDeadlineDays || p.LockDays >= p.BookingMinDays)
            throw new BusinessRuleException("Mốc khóa phải ≥ hạn đặt nhà cung cấp và nhỏ hơn số ngày ký tối thiểu.");
        if (p.SettlementDueDays is < 0 or > 90)
            throw new BusinessRuleException("Hạn tất toán phải từ 0 đến 90 ngày sau ngày cưới.");
        if (p.DepositTransferDays is < 1 or > 30)
            throw new BusinessRuleException("Số ngày giữ sảnh chờ khách chuyển khoản cọc phải từ 1 đến 30 ngày.");
        return effective;
    }

    /// <summary>The values of the policy by key, the way they are stored (one row per key and effective date).</summary>
    public static IReadOnlyDictionary<string, decimal> Values(EventPolicy p) => new Dictionary<string, decimal>
    {
        [EventPolicy.Keys.DepositRatio] = p.DepositRatio,
        [EventPolicy.Keys.MaxDecreaseRatio] = p.MaxDecreaseRatio,
        [EventPolicy.Keys.BookingMinDays] = p.BookingMinDays,
        [EventPolicy.Keys.BookingMaxDays] = p.BookingMaxDays,
        [EventPolicy.Keys.LockDays] = p.LockDays,
        [EventPolicy.Keys.SupplierDeadlineDays] = p.SupplierDeadlineDays,
        [EventPolicy.Keys.SettlementDueDays] = p.SettlementDueDays,
        [EventPolicy.Keys.DepositTransferDays] = p.DepositTransferDays
    };

    /// <summary>Null when not given (the hotline is left as it is); otherwise digits, spaces, dots or +, at most 20 characters.</summary>
    public static string? ValidateHotline(string? hotline)
    {
        var text = hotline?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        if (text.Length > 20 || text.Any(c => !char.IsDigit(c) && c is not (' ' or '.' or '+')))
            throw new BusinessRuleException("Số hotline chỉ gồm chữ số (tối đa 20 ký tự).");
        return text;
    }
}
