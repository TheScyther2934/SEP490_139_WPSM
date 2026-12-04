namespace Domain.Entities;

/// <summary>Bank account that receives transfers. Only one is active; only the Super Admin edits it, every change is logged.</summary>
public partial class PaymentAccount
{
    public int PaymentAccountId { get; set; }
    /// <summary>NAPAS bank BIN (6 digits), used in the VietQR code.</summary>
    public string BankBin { get; set; } = null!;
    public string BankName { get; set; } = null!;
    public string AccountNumber { get; set; } = null!;
    public string AccountHolder { get; set; } = null!;
    public bool IsActive { get; set; }
    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? UpdatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    /// <summary>When SePay confirmed it watches this account (linked to the company of the token); null = saved without a SePay check.</summary>
    public DateTime? ProviderVerifiedAt { get; set; }
}

/// <summary>
/// Payment request ("Phiếu đề nghị thanh toán") of an event: the deposit, then the settlement. Once issued its amount and bank account
/// are frozen (a copy of the account is kept, so a later account change does not alter the QR); a wrong request is cancelled, never edited.
/// Paid in one go, by transfer or cash.
/// </summary>
public partial class PaymentRequest
{
    public int PaymentRequestId { get; set; }
    /// <summary>Transfer content, e.g. MSKDC00000123K7PQ (<see cref="Domain.Rules.PaymentCodePolicy"/>).</summary>
    public string Code { get; set; } = null!;
    public string Kind { get; set; } = null!;
    /// <summary>Settlement: the event. Deposit: set once paid, when the event is created from the draft.</summary>
    public int? ProjectId { get; set; }
    /// <summary>Deposit: the contract draft it belongs to.</summary>
    public int? ContractDraftId { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = null!;
    public string? Note { get; set; }

    public int? PaymentAccountId { get; set; }
    public string? BankBin { get; set; }
    public string? BankName { get; set; }
    public string? AccountNumber { get; set; }
    public string? AccountHolder { get; set; }

    /// <summary>Deposit: the hall is held until then (3 days after issuing, extended when the customer reports a transfer).</summary>
    public DateTime? HoldUntil { get; set; }
    public DateOnly? DueDate { get; set; }
    /// <summary>SHA-256 of the public link token; the token itself is never stored.</summary>
    public string? PublicTokenHash { get; set; }
    public DateTime? LinkExpiresAt { get; set; }
    public DateTime? CustomerReportedAt { get; set; }

    public int CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? IssuedBy { get; set; }
    public DateTime? IssuedAt { get; set; }

    public string? PaidMethod { get; set; }
    public decimal? ReceivedAmount { get; set; }
    public DateTime? PaidAt { get; set; }
    /// <summary>Who collected the cash or confirmed the transfer by hand; null when SePay confirmed it.</summary>
    public int? CollectedBy { get; set; }
    public string BankVerification { get; set; } = Domain.Rules.BankVerification.NotRequired;
    public int? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }

    public decimal OverpaidAmount { get; set; }
    public string RefundStatus { get; set; } = Domain.Rules.RefundStatus.None;
    public int? RefundedBy { get; set; }
    public DateTime? RefundedAt { get; set; }

    public string? CancelKind { get; set; }
    public string? CancelReason { get; set; }
    public int? CancelledBy { get; set; }
    public DateTime? CancelledAt { get; set; }

    /// <summary>PostgreSQL xmin: two people (or a webhook and a person) changing the same request at once, the second fails.</summary>
    public uint RowVersion { get; set; }

    public virtual WeddingProject? Project { get; set; }
    public virtual ContractDraft? ContractDraft { get; set; }
    public virtual PaymentAccount? PaymentAccount { get; set; }
    public virtual ICollection<BankTransaction> Transactions { get; set; } = new List<BankTransaction>();
}

/// <summary>A bank transaction reported by the provider, saved exactly as received before any matching. Never edited except its match.</summary>
public partial class BankTransaction
{
    public int BankTransactionId { get; set; }
    public string Provider { get; set; } = null!;
    /// <summary>Id of the webhook payload (same on every retry): the duplicate guard.</summary>
    public string ProviderTransactionId { get; set; } = null!;
    /// <summary>Id from the reconciliation API when it differs from the webhook id.</summary>
    public string? ProviderAlternateId { get; set; }
    public string Source { get; set; } = null!;
    public string? Gateway { get; set; }
    /// <summary>Bank time (Vietnam), the time used for hold deadlines.</summary>
    public DateTime TransactionDate { get; set; }
    public string AccountNumber { get; set; } = null!;
    public string? SubAccount { get; set; }
    public string? Code { get; set; }
    public string? Content { get; set; }
    public string? Description { get; set; }
    public string TransferType { get; set; } = null!;
    public decimal Amount { get; set; }
    public decimal? Accumulated { get; set; }
    public string? ReferenceCode { get; set; }
    public string RawPayload { get; set; } = null!;
    public DateTime ReceivedAt { get; set; }

    public string MatchStatus { get; set; } = Domain.Rules.BankMatchStatus.Pending;
    public int? PaymentRequestId { get; set; }
    public DateTime? MatchedAt { get; set; }
    /// <summary>Null when matched automatically by the code.</summary>
    public int? MatchedBy { get; set; }
    public string? MatchNote { get; set; }
    public uint RowVersion { get; set; }

    public virtual PaymentRequest? PaymentRequest { get; set; }
}

/// <summary>Append-only payment log (a trigger refuses UPDATE and DELETE). Names are copied so the line stays readable forever.</summary>
public partial class PaymentLog
{
    public long PaymentLogId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string Action { get; set; } = null!;
    public string Message { get; set; } = null!;
    /// <summary>JSON: old/new values, raw provider payload of rejected calls, amounts compared.</summary>
    public string? Detail { get; set; }
    public int? PaymentRequestId { get; set; }
    public string? PaymentCode { get; set; }
    public int? BankTransactionId { get; set; }
    public int? PaymentIssueId { get; set; }
    public int? ProjectId { get; set; }
    public int? ActorUserId { get; set; }
    public string ActorName { get; set; } = null!;
    public string ActorRole { get; set; } = null!;
    public string? IpAddress { get; set; }
    /// <summary>Groups the lines written while handling one webhook, one reconciliation run or one request.</summary>
    public string? CorrelationId { get; set; }
}

/// <summary>A payment problem for the accountant ("Vấn đề thanh toán"). Closing it needs a written resolution; a closed issue is never reopened.</summary>
public partial class PaymentIssue
{
    public int PaymentIssueId { get; set; }
    public string Kind { get; set; } = null!;
    public string Severity { get; set; } = null!;
    public string Status { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string Detail { get; set; } = null!;
    public int? PaymentRequestId { get; set; }
    public int? BankTransactionId { get; set; }
    public int? ProjectId { get; set; }
    public decimal? Amount { get; set; }
    public DateTime OpenedAt { get; set; }
    /// <summary>Null when the system opened it.</summary>
    public int? OpenedBy { get; set; }
    public int? AssignedTo { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public int? ResolvedBy { get; set; }
    public string? Resolution { get; set; }
    public int? RelatedIssueId { get; set; }
    public DateTime? LastRemindedAt { get; set; }
    public uint RowVersion { get; set; }

    public virtual PaymentRequest? PaymentRequest { get; set; }
    public virtual BankTransaction? BankTransaction { get; set; }
}

/// <summary>A file proving a payment step: transfer screenshot, cash receipt, signed contract, refund proof, issue evidence.</summary>
public partial class PaymentEvidence
{
    public int PaymentEvidenceId { get; set; }
    public string Kind { get; set; } = null!;
    public int? PaymentRequestId { get; set; }
    public int? PaymentIssueId { get; set; }
    public Guid FileId { get; set; }
    /// <summary>Null when the customer uploaded it from the public link.</summary>
    public int? UploadedBy { get; set; }
    public string UploaderName { get; set; } = null!;
    public DateTime UploadedAt { get; set; }
    public string? Note { get; set; }

    public virtual StoredFile File { get; set; } = null!;
}
