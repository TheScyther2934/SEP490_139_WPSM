using Domain.Rules;
using Domain.Services;

namespace Domain.Entities;

public partial class PaymentRequest
{
    /// <summary>
    /// The deposit request of a contract draft, issued at once: amount and receiving account frozen (copied), hall held until
    /// <paramref name="holdUntil"/>. Paid in one go.
    /// </summary>
    public static PaymentRequest NewDeposit(string code, int contractDraftId, decimal amount, PaymentAccount account, DateTime holdUntil, int issuedBy, DateTime nowUtc) =>
        new()
        {
            Code = code,
            Kind = PaymentKinds.Deposit,
            ContractDraftId = contractDraftId,
            Amount = amount,
            Status = PaymentRequestStatus.Issued,
            PaymentAccountId = account.PaymentAccountId,
            BankBin = account.BankBin,
            BankName = account.BankName,
            AccountNumber = account.AccountNumber,
            AccountHolder = account.AccountHolder,
            HoldUntil = holdUntil,
            DueDate = DateOnly.FromDateTime(VietnamTime.ConvertUtcToVietnam(holdUntil)),
            CreatedBy = issuedBy,
            CreatedAt = nowUtc,
            IssuedBy = issuedBy,
            IssuedAt = nowUtc
        };

    /// <summary>The settlement request drafted when the Manager reports the event operated: waits for the Accountant, no account copied yet.</summary>
    public static PaymentRequest NewSettlementDraft(string code, int projectId, decimal amount, string? note, int reportedBy, DateTime nowUtc) =>
        new()
        {
            Code = code,
            Kind = PaymentKinds.Settlement,
            ProjectId = projectId,
            Amount = amount,
            Status = PaymentRequestStatus.Draft,
            Note = note,
            CreatedBy = reportedBy,
            CreatedAt = nowUtc
        };

    /// <summary>The Accountant approves the settlement draft: amount recomputed, receiving account frozen (copied), sent to the customer.</summary>
    public void ApproveSettlement(decimal amount, PaymentAccount account, DateOnly dueDate, int approvedBy, DateTime nowUtc)
    {
        if (Status != PaymentRequestStatus.Draft) throw new BusinessRuleException("Phiếu tất toán không còn chờ duyệt.");
        Amount = amount;
        Status = PaymentRequestStatus.Issued;
        PaymentAccountId = account.PaymentAccountId;
        BankBin = account.BankBin;
        BankName = account.BankName;
        AccountNumber = account.AccountNumber;
        AccountHolder = account.AccountHolder;
        DueDate = dueDate;
        ApprovedBy = approvedBy;
        ApprovedAt = nowUtc;
        IssuedBy = approvedBy;
        IssuedAt = nowUtc;
    }

    /// <summary>The Accountant returns the settlement draft to the Manager; the Manager may report again.</summary>
    public void ReturnSettlement(string reason, int returnedBy, DateTime nowUtc)
    {
        if (Status != PaymentRequestStatus.Draft) throw new BusinessRuleException("Chỉ trả lại được phiếu tất toán đang chờ duyệt.");
        Status = PaymentRequestStatus.Cancelled;
        CancelKind = CancelKinds.Manual;
        CancelReason = $"Kế toán trả lại: {reason}";
        CancelledBy = returnedBy;
        CancelledAt = nowUtc;
    }

    /// <summary>Paid by bank transfers assigned by the Accountant (one, or several merged); the bank proves it, the excess is flagged for refund.</summary>
    public void PayByAssignedTransfers(decimal received, DateTime paidAtUtc, int assignedBy)
    {
        EnsureOpen();
        Status = PaymentRequestStatus.Paid;
        PaidMethod = PaymentMethods.Bank;
        ReceivedAmount = received;
        PaidAt = paidAtUtc;
        CollectedBy = assignedBy;
        BankVerification = Rules.BankVerification.Verified;
        if (received <= Amount) return;
        OverpaidAmount = received - Amount;
        RefundStatus = Rules.RefundStatus.Pending;
    }

    /// <summary>The excess was refunded by hand (proof stored as evidence).</summary>
    public void MarkRefunded(int refundedBy, DateTime nowUtc)
    {
        if (RefundStatus != Rules.RefundStatus.Pending) throw new BusinessRuleException("Phiếu này không có tiền thừa chờ hoàn.");
        RefundStatus = Rules.RefundStatus.Refunded;
        RefundedBy = refundedBy;
        RefundedAt = nowUtc;
    }

    private void EnsureOpen()
    {
        if (Status != PaymentRequestStatus.Issued)
            throw new BusinessRuleException(Status == PaymentRequestStatus.Paid ? "Phiếu này đã được thanh toán." : "Phiếu này không còn chờ thanh toán.");
    }

    /// <summary>The accountant collected the whole amount in cash (also when the customer paid part by transfer: cash rules, the accountant answers for it).</summary>
    public void ConfirmCash(int collectedBy, DateTime nowUtc)
    {
        EnsureOpen();
        Status = PaymentRequestStatus.Paid;
        PaidMethod = PaymentMethods.Cash;
        ReceivedAmount = Amount;
        PaidAt = nowUtc;
        CollectedBy = collectedBy;
        BankVerification = Rules.BankVerification.NotRequired;
    }

    /// <summary>The accountant confirmed a transfer by hand (screenshot attached) before SePay reported it: awaiting the bank match.</summary>
    public void ConfirmTransferByHand(int confirmedBy, DateTime nowUtc)
    {
        EnsureOpen();
        Status = PaymentRequestStatus.Paid;
        PaidMethod = PaymentMethods.Bank;
        ReceivedAmount = Amount;
        PaidAt = nowUtc;
        CollectedBy = confirmedBy;
        BankVerification = Rules.BankVerification.AwaitingBank;
    }

    /// <summary>The hall hold of the deposit request follows its draft (change of the way to pay).</summary>
    public void MoveHold(DateTime holdUntil)
    {
        EnsureOpen();
        HoldUntil = holdUntil;
        DueDate = DateOnly.FromDateTime(VietnamTime.ConvertUtcToVietnam(holdUntil));
    }

    public void Cancel(string kind, string reason, int? cancelledBy, DateTime nowUtc)
    {
        EnsureOpen();
        Status = PaymentRequestStatus.Cancelled;
        CancelKind = kind;
        CancelReason = reason;
        CancelledBy = cancelledBy;
        CancelledAt = nowUtc;
    }
}

public partial class ContractDraft
{
    /// <summary>Locks the content, records the way to pay and holds the slot (<see cref="ContractDraftPolicy.HoldUntil"/>).</summary>
    public void Issue(int issuedBy, DateTime nowUtc, DateOnly todayVn, string option, int transferDays, int lockDays)
    {
        Status = ContractDraftStatus.Issued;
        IssuedBy = issuedBy;
        IssuedAt = nowUtc;
        PriceDay = todayVn;
        PaymentOption = option;
        TransferDays = transferDays;
        HoldUntil = ContractDraftPolicy.HoldUntil(option, nowUtc, transferDays, EventDate, lockDays);
    }

    /// <summary>A new way to pay (checked by <see cref="ContractDraftPolicy.EnsureCanChangeOption"/>); the hold is counted again from the issue time.</summary>
    public void ChangeOption(string option, DateTime holdUntil)
    {
        PaymentOption = option;
        HoldUntil = holdUntil;
        TransferRemindedAt = null;
    }

    public void MarkConverted(int projectId, DateTime nowUtc)
    {
        Status = ContractDraftStatus.Converted;
        ProjectId = projectId;
        ConvertedAt = nowUtc;
    }

    public void Cancel(string reason, int? cancelledBy, DateTime nowUtc)
    {
        Status = ContractDraftStatus.Cancelled;
        CancelReason = reason;
        CancelledBy = cancelledBy;
        CancelledAt = nowUtc;
    }
}

public partial class PaymentIssue
{
    /// <summary>A problem raised by the matching or a person: open, with the transaction / request it is about.</summary>
    public static PaymentIssue Open(string kind, string severity, string title, string detail, int? openedBy, DateTime nowUtc,
        int? requestId = null, int? transactionId = null, int? projectId = null, decimal? amount = null) =>
        new()
        {
            Kind = kind, Severity = severity, Status = PaymentIssueStatus.Open, Title = title, Detail = detail, OpenedBy = openedBy, OpenedAt = nowUtc,
            PaymentRequestId = requestId, BankTransactionId = transactionId, ProjectId = projectId, Amount = amount
        };

    /// <summary>Closed with a written resolution (CK_PaymentIssues_Resolved: at least 10 characters); never reopened.</summary>
    public void Resolve(string resolution, int resolvedBy, DateTime nowUtc)
    {
        PaymentIssuePolicy.EnsureOpen(Status);
        Status = PaymentIssueStatus.Resolved;
        Resolution = resolution;
        ResolvedBy = resolvedBy;
        ResolvedAt = nowUtc;
        AssignedTo ??= resolvedBy;
    }

    /// <summary>Someone works on it now: shown in the list so two people do not handle it twice.</summary>
    public void Take(int userId)
    {
        PaymentIssuePolicy.EnsureOpen(Status);
        Status = PaymentIssueStatus.InProgress;
        AssignedTo = userId;
    }
}
