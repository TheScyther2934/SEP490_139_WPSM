namespace Domain.Rules;

/// <summary>Statuses of a stage-2 adjustment proposal (CK_ServiceAdjustments_Status).</summary>
public static class ServiceAdjustmentStatus
{
    public const string Pending = "Pending";
    public const string Confirmed = "Confirmed";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";
    public const string Expired = "Expired";
    public static readonly IReadOnlyList<string> All = [Pending, Confirmed, Rejected, Withdrawn, Expired];
}

/// <summary>
/// Stage-2 adjustments need the customer's confirmation: the operator proposes, the customer confirms (applied) or refuses with a reason.
/// A proposal not answered expires on the lock date. Pure functions.
/// </summary>
public static class ServiceAdjustmentPolicy
{
    public static void EnsurePending(string status)
    {
        if (status == ServiceAdjustmentStatus.Pending) return;
        throw new BusinessRuleException(status switch
        {
            ServiceAdjustmentStatus.Confirmed => "Đề xuất này đã được xác nhận.",
            ServiceAdjustmentStatus.Rejected => "Đề xuất này đã bị từ chối.",
            ServiceAdjustmentStatus.Withdrawn => "Người phụ trách đã rút lại hoặc thay đề xuất này.",
            ServiceAdjustmentStatus.Expired => "Đề xuất đã hết hiệu lực (qua ngày khóa dịch vụ).",
            _ => "Đề xuất không còn chờ xác nhận."
        });
    }

    /// <summary>The lock date is the last day nothing can change any more: a proposal answered on or after it has expired.</summary>
    public static bool IsExpired(DateOnly expiresOn, DateOnly todayVn) => todayVn >= expiresOn;

    public static string EnsureRejectReason(string? reason)
    {
        var text = (reason ?? "").Trim();
        if (text.Length < 5) throw new BusinessRuleException("Cho người phụ trách biết lý do (ít nhất 5 ký tự).");
        return text.Length > 500 ? text[..500] : text;
    }

    /// <summary>A proposal identical to the current services changes nothing.</summary>
    public static void EnsureChanges(IReadOnlyCollection<AdjustedLine> current, IReadOnlyCollection<AdjustedLine> proposed)
    {
        static string Key(IEnumerable<AdjustedLine> lines) =>
            string.Join("|", lines.OrderBy(l => l.CatalogItemId).Select(l => $"{l.CatalogItemId}:{l.Description.Trim()}:{l.Quantity}:{l.UnitPrice:0.##}"));
        if (Key(current) == Key(proposed)) throw new BusinessRuleException("Đề xuất giống dịch vụ hiện tại, không có gì thay đổi.");
    }
}
