namespace Domain.Rules;

/// <summary>Stored values of the payment tables. Kept in one place because the CHECK constraints list the same values.</summary>
public static class PaymentRequestStatus
{
    /// <summary>Being prepared by the accountant: no code shown to the customer, no hall held.</summary>
    public const string Draft = "Draft";
    /// <summary>Content locked, QR and link available, waiting for the money.</summary>
    public const string Issued = "Issued";
    /// <summary>Settlement cash recorded by the manager, waiting for the accountant.</summary>
    public const string AwaitingApproval = "AwaitingApproval";
    public const string Paid = "Paid";
    public const string Cancelled = "Cancelled";

    public static readonly IReadOnlyList<string> All = [Draft, Issued, AwaitingApproval, Paid, Cancelled];
    /// <summary>At most one open request per event and kind.</summary>
    public static readonly IReadOnlyList<string> Open = [Draft, Issued, AwaitingApproval];
}

public static class PaymentMethods
{
    public const string Bank = "Bank";
    /// <summary>Also used when a customer pays part in cash and part by transfer: the accountant collects and answers for it.</summary>
    public const string Cash = "Cash";
    public static readonly IReadOnlyList<string> All = [Bank, Cash];
}

/// <summary>Whether a paid request is backed by a bank transaction.</summary>
public static class BankVerification
{
    /// <summary>Cash: nothing to match.</summary>
    public const string NotRequired = "NotRequired";
    /// <summary>Confirmed by hand before SePay reported the money.</summary>
    public const string AwaitingBank = "AwaitingBank";
    public const string Verified = "Verified";
    public static readonly IReadOnlyList<string> All = [NotRequired, AwaitingBank, Verified];
}

/// <summary>Overpaid money is always returned to the customer.</summary>
public static class RefundStatus
{
    public const string None = "None";
    public const string Pending = "Pending";
    public const string Refunded = "Refunded";
    public static readonly IReadOnlyList<string> All = [None, Pending, Refunded];
}

public static class CancelKinds
{
    public const string Manual = "Manual";
    /// <summary>The hall hold ran out before the money arrived.</summary>
    public const string Expired = "Expired";
    public static readonly IReadOnlyList<string> All = [Manual, Expired];
}

/// <summary>Bank transactions reported by the provider (SePay).</summary>
public static class BankTransactionSource
{
    public const string Webhook = "Webhook";
    /// <summary>Found by the hourly reconciliation against the provider API (a missed webhook).</summary>
    public const string Reconcile = "Reconcile";
    /// <summary>Sent by the local simulator script while testing.</summary>
    public const string Simulator = "Simulator";
    public static readonly IReadOnlyList<string> All = [Webhook, Reconcile, Simulator];
}

public static class BankMatchStatus
{
    /// <summary>Saved, matching not run yet.</summary>
    public const string Pending = "Pending";
    public const string Matched = "Matched";
    /// <summary>Money in that fits no request: listed for the accountant with an issue.</summary>
    public const string Unmatched = "Unmatched";
    /// <summary>Money out, or another account: logged and left alone.</summary>
    public const string Ignored = "Ignored";
    public static readonly IReadOnlyList<string> All = [Pending, Matched, Unmatched, Ignored];
}

public static class PaymentIssueKinds
{
    public const string UnmatchedTransfer = "UnmatchedTransfer";
    public const string Overpaid = "Overpaid";
    public const string Underpaid = "Underpaid";
    public const string DoublePayment = "DoublePayment";
    public const string PaidAfterCancel = "PaidAfterCancel";
    public const string PaidAfterHold = "PaidAfterHold";
    public const string ManualWithoutBank = "ManualWithoutBank";
    public const string AmountMismatch = "AmountMismatch";
    public const string WebhookRejected = "WebhookRejected";
    public const string MissedWebhook = "MissedWebhook";
    public const string Reversal = "Reversal";
    public static readonly IReadOnlyList<string> All =
        [UnmatchedTransfer, Overpaid, Underpaid, DoublePayment, PaidAfterCancel, PaidAfterHold, ManualWithoutBank, AmountMismatch, WebhookRejected, MissedWebhook, Reversal];
}

public static class PaymentIssueSeverity
{
    public const string Normal = "Normal";
    public const string Critical = "Critical";
    public static readonly IReadOnlyList<string> All = [Normal, Critical];
}

public static class PaymentIssueStatus
{
    public const string Open = "Open";
    public const string InProgress = "InProgress";
    public const string Resolved = "Resolved";
    public static readonly IReadOnlyList<string> All = [Open, InProgress, Resolved];
}

public static class PaymentEvidenceKinds
{
    /// <summary>Transfer screenshot from the customer (link page) or the accountant.</summary>
    public const string TransferProof = "TransferProof";
    public const string CashReceipt = "CashReceipt";
    /// <summary>Photo of the contract signed by the customer; required to confirm a deposit.</summary>
    public const string SignedContract = "SignedContract";
    public const string RefundProof = "RefundProof";
    public const string IssueEvidence = "IssueEvidence";
    public static readonly IReadOnlyList<string> All = [TransferProof, CashReceipt, SignedContract, RefundProof, IssueEvidence];
}

/// <summary>What a payment log line records. Every step from creating a request to the provider's webhook writes one line.</summary>
public static class PaymentLogActions
{
    public const string RequestCreated = "RequestCreated";
    public const string RequestUpdated = "RequestUpdated";
    public const string RequestIssued = "RequestIssued";
    public const string QrShown = "QrShown";
    public const string LinkSent = "LinkSent";
    public const string LinkOpened = "LinkOpened";
    public const string CustomerReportedTransfer = "CustomerReportedTransfer";
    public const string WebhookReceived = "WebhookReceived";
    public const string WebhookDuplicate = "WebhookDuplicate";
    public const string WebhookRejected = "WebhookRejected";
    public const string TransactionIgnored = "TransactionIgnored";
    public const string TransactionMatched = "TransactionMatched";
    public const string TransactionUnmatched = "TransactionUnmatched";
    public const string ManualConfirmed = "ManualConfirmed";
    public const string CashCollected = "CashCollected";
    public const string ApprovalRequested = "ApprovalRequested";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Paid = "Paid";
    public const string OverpaidFlagged = "OverpaidFlagged";
    public const string Refunded = "Refunded";
    public const string Cancelled = "Cancelled";
    public const string Expired = "Expired";
    public const string HoldExtended = "HoldExtended";
    /// <summary>The accountant changed the way the customer pays the deposit (cash / counter transfer / transfer from home).</summary>
    public const string OptionChanged = "OptionChanged";
    /// <summary>A customer account was created before the deposit (transfer from home).</summary>
    public const string CustomerAccountCreated = "CustomerAccountCreated";
    /// <summary>The customer transferring from home was reminded that the deadline is near.</summary>
    public const string TransferReminded = "TransferReminded";
    /// <summary>The event could not be created by itself after the money arrived (the accountant creates it by hand).</summary>
    public const string AutoConvertFailed = "AutoConvertFailed";
    public const string ReconcileRun = "ReconcileRun";
    public const string IssueOpened = "IssueOpened";
    public const string IssueUpdated = "IssueUpdated";
    public const string IssueResolved = "IssueResolved";
    public const string EvidenceAdded = "EvidenceAdded";
    public const string BankAccountChanged = "BankAccountChanged";
    public const string BankAccountVerified = "BankAccountVerified";
    public const string SepayConnectionChanged = "SepayConnectionChanged";
}

/// <summary>Who did a logged step when it was not a signed-in user.</summary>
public static class PaymentActors
{
    public const string System = "System";
    public const string Customer = "Customer";
    public const string Provider = "SePay";
}
