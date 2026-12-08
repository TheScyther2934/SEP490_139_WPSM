namespace Application.Persistence;

/// <summary>One payment issue in the Accountant's list.</summary>
public sealed record PaymentIssueRow(int Id, string Kind, string KindLabel, string Severity, string Status, string Title, decimal? Amount, string? PaymentCode,
    string? ProjectCode, DateTime OpenedAt, string? OpenedByName, string? AssignedToName, DateTime? ResolvedAt, bool HasTransfer);

/// <summary>The bank transfer of an issue, as the bank reported it.</summary>
public sealed record PaymentIssueTransfer(int Id, DateTime TransactionDate, decimal Amount, string TransferType, string? Content, string? ReferenceCode,
    string AccountNumber, string MatchStatus, string? MatchNote);

/// <summary>The request an issue is about (deposit or settlement).</summary>
public sealed record PaymentIssueRequest(int Id, string Code, string Kind, string Status, decimal Amount, decimal? ReceivedAmount, decimal OverpaidAmount,
    string RefundStatus, string? CustomerName, string? ProjectCode);

public sealed record PaymentIssueEvidenceItem(int Id, string Kind, Guid FileId, string FileName, string UploaderName, DateTime UploadedAt, string? Note);

public sealed record PaymentIssueLogLine(DateTime OccurredAt, string Action, string Message, string ActorName, string ActorRole);

/// <summary>Another open issue with a transfer, which can be merged into this one (customer paid in two transfers).</summary>
public sealed record PaymentIssueMergeCandidate(int Id, string Title, decimal Amount, DateTime TransactionDate, string? Content);

/// <summary>An issue with what the Accountant needs to handle it; RefundOwed is what a refund may cover (0 = no refund here).</summary>
public sealed record PaymentIssueDetail(PaymentIssueRow Summary, string Detail, string? Resolution, string? ResolvedByName, PaymentIssueTransfer? Transfer,
    PaymentIssueRequest? Request, decimal RefundOwed, bool CanAssign, IReadOnlyList<PaymentIssueEvidenceItem> Evidence, IReadOnlyList<PaymentIssueLogLine> Logs,
    IReadOnlyList<PaymentIssueMergeCandidate> MergeCandidates);

public interface IPaymentIssueReads
{
    /// <summary>status: Open (open or in progress, default), Resolved, All. Critical first, then oldest.</summary>
    Task<IReadOnlyList<PaymentIssueRow>> ListAsync(string? status, string? severity, string? search, CancellationToken cancellationToken = default);
    Task<PaymentIssueDetail?> GetAsync(int id, CancellationToken cancellationToken = default);
    /// <summary>Open issues, and how many of them are critical (menu badge).</summary>
    Task<(int Open, int Critical)> CountOpenAsync(CancellationToken cancellationToken = default);
}
