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
