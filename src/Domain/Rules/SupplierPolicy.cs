namespace Domain.Rules;

/// <summary>Luật nghiệp vụ cho danh mục nhà cung cấp (Supplier) và chi phí trả nhà cung cấp (SupplierPayment).</summary>
public static class SupplierPolicy
{
    public static readonly IReadOnlyList<string> Statuses = ["Active", "Inactive"];

    public static (string Name, string? Phone, string ServiceType) ValidateDetails(string? name, string? phone, string? serviceType)
    {
        var validName = name?.Trim();
        if (string.IsNullOrWhiteSpace(validName)) throw new BusinessRuleException("Tên nhà cung cấp không được để trống.");
        var validType = serviceType?.Trim();
        if (string.IsNullOrWhiteSpace(validType)) throw new BusinessRuleException("Loại dịch vụ của nhà cung cấp không được để trống.");
        var validPhone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        return (validName, validPhone, validType);
    }

    public static string ValidateStatus(string? status)
    {
        if (status is null || !Statuses.Contains(status)) throw new BusinessRuleException("Trạng thái nhà cung cấp không hợp lệ.");
        return status;
    }

    /// <summary>Mỗi khoản chi gắn đúng một dòng dịch vụ: hoặc SpecItem (giai đoạn 1/2), hoặc AddonContractItem (hợp đồng phát sinh).</summary>
    public static void ValidateLine(int? specItemId, int? addonItemId)
    {
        if (specItemId is null == addonItemId is null)
            throw new BusinessRuleException("Khoản chi cho nhà cung cấp phải gắn đúng một dòng dịch vụ.");
    }

    public static (string Description, decimal Amount) ValidateAmount(string? description, decimal amount)
    {
        var validDescription = description?.Trim();
        if (string.IsNullOrWhiteSpace(validDescription)) throw new BusinessRuleException("Nội dung khoản chi không được để trống.");
        if (amount <= 0) throw new BusinessRuleException("Số tiền phải lớn hơn 0.");
        return (validDescription, amount);
    }
}
