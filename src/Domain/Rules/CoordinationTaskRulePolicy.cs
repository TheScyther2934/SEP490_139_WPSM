namespace Domain.Rules;

/// <summary>Rule details after validation: name trimmed, exactly one timing mode kept.</summary>
public sealed record CoordinationTaskRuleDetails(
    string Category, int SortOrder, string TaskName, bool PerItem, string Department,
    int? DayOffset, TimeOnly? AtTime, int? MinutesBeforeSlot, bool ProofRequired);

/// <summary>
/// Admin configuration (CoordinationTaskRules) for CoordinationPlan.EnsureTasksAsync: which category generates which
/// preparation task, with what name, department, timing and proof requirement. Replaces the rules once hard-coded there.
/// </summary>
public static class CoordinationTaskRulePolicy
{
    public static readonly IReadOnlyList<string> Departments = ["Kitchen", "Service", "Decor", "Tech-MC"];

    public static CoordinationTaskRuleDetails Validate(string? category, int sortOrder, string? taskName, bool perItem, string? department,
        int? dayOffset, TimeOnly? atTime, int? minutesBeforeSlot, bool proofRequired)
    {
        if (string.IsNullOrWhiteSpace(category)) throw new BusinessRuleException("Danh mục dịch vụ là bắt buộc.");
        if (sortOrder is < 0 or > 99) throw new BusinessRuleException("Thứ tự phải từ 0 đến 99.");

        var name = (taskName ?? "").Trim();
        if (name.Length is < 3 or > 200) throw new BusinessRuleException("Tên nhiệm vụ cần từ 3 đến 200 ký tự.");
        if (perItem)
        {
            if (!name.Contains("{0}")) throw new BusinessRuleException("Nhiệm vụ sinh theo từng dòng dịch vụ phải có \"{0}\" trong tên để chèn tên dịch vụ.");
        }
        else if (name.Contains('{') || name.Contains('}'))
            throw new BusinessRuleException("Nhiệm vụ chung cho cả danh mục không được chứa { hoặc } trong tên.");

        if (department is null || !Departments.Contains(department)) throw new BusinessRuleException("Bộ phận không hợp lệ.");

        var hasDay = dayOffset is not null || atTime is not null;
        var hasSlot = minutesBeforeSlot is not null;
        if (hasDay == hasSlot)
            throw new BusinessRuleException("Chọn đúng một cách tính hạn: theo số ngày trước ngày cưới (kèm giờ), hoặc theo số phút trước giờ bắt đầu tiệc.");
        if (hasDay)
        {
            if (dayOffset is null || atTime is null) throw new BusinessRuleException("Cần cả số ngày trước ngày cưới và giờ trong ngày.");
            if (dayOffset is < -30 or > 0) throw new BusinessRuleException("Số ngày trước ngày cưới phải từ 0 đến 30.");
            return new CoordinationTaskRuleDetails(category.Trim(), sortOrder, name, perItem, department, dayOffset, atTime, null, proofRequired);
        }
        if (minutesBeforeSlot is < 0 or > 1440) throw new BusinessRuleException("Số phút trước giờ bắt đầu phải từ 0 đến 1440.");
        return new CoordinationTaskRuleDetails(category.Trim(), sortOrder, name, perItem, department, null, null, minutesBeforeSlot, proofRequired);
    }
}
