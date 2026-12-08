using Domain.Services;

namespace Domain.Rules;

/// <summary>
/// Payment issues ("Vấn đề thanh toán", payment flow step 4): what the Accountant may do with a problem the matching (or a person) raised.
/// A closed issue is never reopened; every way out needs a written reason. No partial payments: a request is paid only when the money
/// assigned to it reaches its amount (several transfers may be merged), any excess is refunded by hand with its proof. Pure functions.
/// </summary>
public static class PaymentIssuePolicy
{
    public const int MinResolutionLength = 10;

    /// <summary>Kinds an Accountant may open by hand (the others come from the matching).</summary>
    public static readonly IReadOnlyList<string> ManualKinds =
        [PaymentIssueKinds.MissedWebhook, PaymentIssueKinds.AmountMismatch, PaymentIssueKinds.Reversal, PaymentIssueKinds.ManualWithoutBank, PaymentIssueKinds.UnmatchedTransfer];

    public static string Label(string kind) => kind switch
    {
        PaymentIssueKinds.UnmatchedTransfer => "Tiền vào chưa khớp phiếu",
        PaymentIssueKinds.Overpaid => "Khách chuyển thừa",
        PaymentIssueKinds.Underpaid => "Khách chuyển thiếu",
        PaymentIssueKinds.DoublePayment => "Trả trùng",
        PaymentIssueKinds.PaidAfterCancel => "Tiền vào phiếu đã hủy",
        PaymentIssueKinds.PaidAfterHold => "Tiền vào sau hạn giữ sảnh",
        PaymentIssueKinds.ManualWithoutBank => "Xác nhận tay chưa thấy tiền",
        PaymentIssueKinds.AmountMismatch => "Lệch số tiền",
        PaymentIssueKinds.WebhookRejected => "Webhook bị từ chối",
        PaymentIssueKinds.MissedWebhook => "Khách báo đã chuyển, chưa thấy tiền",
        PaymentIssueKinds.Reversal => "Giao dịch bị hoàn/đảo",
        _ => kind
    };

    public static void EnsureOpen(string status)
    {
        if (status == PaymentIssueStatus.Resolved) throw new BusinessRuleException("Vấn đề đã đóng, không mở lại được. Hãy mở vấn đề mới nếu cần.");
    }

    public static string EnsureResolution(string? text)
    {
        var value = (text ?? "").Trim();
        if (value.Length < MinResolutionLength) throw new BusinessRuleException($"Ghi cách xử lý (ít nhất {MinResolutionLength} ký tự) để người sau đọc hiểu.");
        return value.Length > 2000 ? value[..2000] : value;
    }

    public static (string Kind, string Severity, string Title, string Detail) EnsureManual(string? kind, string? severity, string? title, string? detail)
    {
        var k = (kind ?? "").Trim();
        if (!ManualKinds.Contains(k)) throw new BusinessRuleException("Chọn loại vấn đề trong danh sách.");
        var s = severity == PaymentIssueSeverity.Critical ? PaymentIssueSeverity.Critical : PaymentIssueSeverity.Normal;
        var t = (title ?? "").Trim();
        if (t.Length < 5) throw new BusinessRuleException("Nhập tiêu đề vấn đề (ít nhất 5 ký tự).");
        var d = (detail ?? "").Trim();
        if (d.Length < MinResolutionLength) throw new BusinessRuleException($"Mô tả vấn đề (ít nhất {MinResolutionLength} ký tự).");
        return (k, s, t.Length > 200 ? t[..200] : t, d.Length > 2000 ? d[..2000] : d);
    }

    /// <summary>
    /// Money assigned by hand to a request: the transfers are unmatched money in, the request waits for payment, and together they reach its
    /// amount (one or several transfers; never a partial payment).
    /// </summary>
    public static void EnsureCanAssign(IReadOnlyCollection<(string MatchStatus, string TransferType, decimal Amount)> transfers, string requestStatus, decimal requestAmount)
    {
        if (transfers.Count == 0) throw new BusinessRuleException("Vấn đề này không gắn giao dịch ngân hàng nào để gán.");
        if (transfers.Any(t => t.MatchStatus != BankMatchStatus.Unmatched || t.TransferType != "in"))
            throw new BusinessRuleException("Chỉ gán được tiền vào chưa khớp phiếu nào.");
        if (requestStatus == PaymentRequestStatus.Draft) throw new BusinessRuleException("Phiếu chưa được duyệt gửi khách.");
        if (requestStatus != PaymentRequestStatus.Issued)
            throw new BusinessRuleException(requestStatus == PaymentRequestStatus.Paid ? "Phiếu đã thanh toán: tiền này cần hoàn lại cho khách." : "Phiếu không còn chờ thanh toán.");
        var total = transfers.Sum(t => t.Amount);
        if (total < requestAmount)
            throw new BusinessRuleException($"Chưa đủ: {EventStageRules.Vnd(total)} / {EventStageRules.Vnd(requestAmount)}. Gộp thêm giao dịch khách chuyển bổ sung, hoặc hoàn tiền.");
    }

    /// <summary>
    /// A refund recorded by hand, with its proof: the excess of an overpaid request, or the whole of a transfer that belongs to no request
    /// (unmatched, double, after cancel). The amount must be the one owed, so the books stay exact.
    /// </summary>
    public static void EnsureRefund(decimal amount, decimal owed, bool hasProof)
    {
        if (owed <= 0) throw new BusinessRuleException("Vấn đề này không có khoản nào phải hoàn.");
        if (!hasProof) throw new BusinessRuleException("Tải lên chứng từ hoàn tiền (ảnh chuyển khoản hoặc phiếu chi).");
        if (amount != owed) throw new BusinessRuleException($"Số tiền hoàn phải đúng {EventStageRules.Vnd(owed)} (đã nhập {EventStageRules.Vnd(amount)}).");
    }

    /// <summary>Critical issues still open 24 hours after they were opened (or last reminded) are reminded again.</summary>
    public static bool NeedsReminder(string severity, string status, DateTime openedAtUtc, DateTime? lastRemindedAtUtc, DateTime nowUtc) =>
        severity == PaymentIssueSeverity.Critical && status != PaymentIssueStatus.Resolved
        && (lastRemindedAtUtc ?? openedAtUtc) <= nowUtc.AddHours(-24);
}
