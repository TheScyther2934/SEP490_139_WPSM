using Domain.Services;

namespace Domain.Rules;

/// <summary>
/// Settlement request (phiếu tất toán MSKTT, payment flow step 7): the Manager in charge reports the event operated (everything final, nothing
/// more can be added), the system drafts the request for the remainder, the Accountant approves it (then it is sent to the customer with the
/// SePay QR) or returns it with a reason. Paid by transfer (SePay match) or in cash recorded by the Accountant only. Pure functions.
/// </summary>
public static class SettlementRequestPolicy
{
    public const int MinReasonLength = 5;

    /// <summary>
    /// The Manager in charge (not a co-operator, who only watches) reports the event operated: from the event day on, on an event not yet
    /// settled, once (a returned request may be reported again).
    /// </summary>
    public static void EnsureCanReportDone(bool isManagerInCharge, string eventStatus, DateOnly eventDate, DateOnly todayVn, bool hasActiveRequest)
    {
        if (!isManagerInCharge) throw new BusinessRuleException("Chỉ quản lý phụ trách sự kiện được báo đã điều hành xong.");
        if (eventStatus == EventStatus.Cancelled) throw new BusinessRuleException("Sự kiện đã hủy.");
        if (eventStatus is EventStatus.Settled or EventStatus.Closed) throw new BusinessRuleException("Sự kiện đã tất toán.");
        if (eventStatus == EventStatus.Adjusting) throw new BusinessRuleException("Sự kiện chưa khóa dịch vụ, chưa thể báo điều hành xong.");
        if (todayVn < eventDate) throw new BusinessRuleException($"Chỉ báo điều hành xong từ ngày tổ chức ({eventDate:dd/MM/yyyy}).");
        if (hasActiveRequest) throw new BusinessRuleException("Sự kiện đã báo điều hành xong, phiếu tất toán đang chờ kế toán hoặc khách.");
    }

    /// <summary>A request needs something to collect; with nothing left the Accountant issues the settlement receipt directly.</summary>
    public static void EnsureSomethingDue(decimal outstanding)
    {
        if (outstanding <= 0)
            throw new BusinessRuleException("Không còn khoản phải thu: kế toán phát hành biên nhận tất toán mà không cần phiếu.");
    }

    public static void EnsureCanApprove(string requestStatus, bool hasReceivingAccount)
    {
        if (requestStatus != PaymentRequestStatus.Draft) throw new BusinessRuleException("Phiếu tất toán không còn chờ duyệt.");
        if (!hasReceivingAccount) throw new BusinessRuleException("Chưa có tài khoản nhận tiền. Admin cần đặt tài khoản nhận tiền trước khi gửi phiếu cho khách.");
    }

    public static string EnsureReturnReason(string requestStatus, string? reason)
    {
        if (requestStatus != PaymentRequestStatus.Draft) throw new BusinessRuleException("Chỉ trả lại được phiếu tất toán đang chờ duyệt.");
        var value = (reason ?? "").Trim();
        if (value.Length < MinReasonLength) throw new BusinessRuleException($"Nhập lý do trả lại (ít nhất {MinReasonLength} ký tự) để quản lý biết cần sửa gì.");
        return value.Length > 450 ? value[..450] : value;
    }

    /// <summary>Cash is recorded by the Accountant only, on a request sent to the customer, for the exact amount (no partial payments).</summary>
    public static void EnsureCanCollectCash(string requestStatus, decimal requestAmount, decimal amount)
    {
        if (requestStatus == PaymentRequestStatus.Draft) throw new BusinessRuleException("Phiếu tất toán chưa được duyệt.");
        if (requestStatus != PaymentRequestStatus.Issued) throw new BusinessRuleException("Phiếu tất toán không còn chờ thanh toán.");
        if (amount != requestAmount)
            throw new BusinessRuleException($"Tất toán thu một lần đúng {EventStageRules.Vnd(requestAmount)} (đã nhập {EventStageRules.Vnd(amount)}).");
    }
}
