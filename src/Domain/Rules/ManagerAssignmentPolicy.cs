namespace Domain.Rules;

public static class ManagerAssignmentKinds
{
    /// <summary>The Accountant gives the event to a Manager (at booking, or again after a refusal or an expiry).</summary>
    public const string Assignment = "Assignment";
    /// <summary>The Manager in charge hands the event over to another Manager.</summary>
    public const string Handover = "Handover";
    public static readonly IReadOnlyList<string> All = [Assignment, Handover];
}

public static class ManagerAssignmentStatus
{
    public const string Pending = "Pending";
    public const string Accepted = "Accepted";
    public const string Refused = "Refused";
    public const string Expired = "Expired";
    /// <summary>Replaced by the Accountant (another Manager chosen) or withdrawn by the Manager who asked for the handover.</summary>
    public const string Cancelled = "Cancelled";
    public static readonly IReadOnlyList<string> All = [Pending, Accepted, Refused, Expired, Cancelled];
}

/// <summary>
/// One Manager per event, who must accept it within 24 hours. Before acceptance the Accountant may give it to someone else; afterwards only
/// the Manager in charge hands it over (the receiver accepts too). Co-operators only watch. Pure functions.
/// </summary>
public static class ManagerAssignmentPolicy
{
    public static readonly TimeSpan AnswerWithin = TimeSpan.FromHours(24);

    /// <summary>Only the Manager in charge who accepted the event changes it; co-operators and a Manager who has not accepted only read.</summary>
    public static bool CanOperate(int managerInCharge, DateTime? awaitingManagerSince, int userId) => managerInCharge == userId && awaitingManagerSince is null;

    public static void EnsurePending(string status)
    {
        if (status == ManagerAssignmentStatus.Pending) return;
        throw new BusinessRuleException(status switch
        {
            ManagerAssignmentStatus.Accepted => "Yêu cầu này đã được nhận.",
            ManagerAssignmentStatus.Refused => "Yêu cầu này đã bị từ chối.",
            ManagerAssignmentStatus.Expired => "Yêu cầu đã quá hạn 24 giờ.",
            _ => "Yêu cầu này đã bị hủy hoặc được giao cho người khác."
        });
    }

    public static bool IsOverdue(DateTime dueAtUtc, DateTime nowUtc) => nowUtc >= dueAtUtc;

    public static string EnsureReason(string? reason, string what)
    {
        var text = (reason ?? "").Trim();
        if (text.Length < 5) throw new BusinessRuleException($"Ghi {what} (ít nhất 5 ký tự).");
        return text.Length > 500 ? text[..500] : text;
    }

    /// <summary>The Accountant chooses a Manager only while nobody accepted the event; after that the Manager in charge hands it over.</summary>
    public static void EnsureCanReassign(DateTime? awaitingManagerSince, string eventStatus)
    {
        if (eventStatus is "Cancelled" or "Settled" or "Closed") throw new BusinessRuleException("Sự kiện đã kết thúc, không giao lại được.");
        if (awaitingManagerSince is null)
            throw new BusinessRuleException("Quản lý phụ trách đã nhận sự kiện. Chỉ quản lý đó chuyển giao được cho người khác.");
    }

    public static void EnsureCanHandOver(int managerInCharge, DateTime? awaitingManagerSince, int userId, int toManagerId, string eventStatus)
    {
        if (!CanOperate(managerInCharge, awaitingManagerSince, userId)) throw new BusinessRuleException("Chỉ quản lý phụ trách đã nhận sự kiện mới chuyển giao được.");
        if (eventStatus is "Cancelled" or "Settled" or "Closed") throw new BusinessRuleException("Sự kiện đã kết thúc, không chuyển giao được.");
        if (toManagerId == userId) throw new BusinessRuleException("Chọn một quản lý khác để chuyển giao.");
    }
}
