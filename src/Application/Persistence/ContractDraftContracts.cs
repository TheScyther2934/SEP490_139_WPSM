namespace Application.Persistence;

/// <summary>The contract form of the accountant: the same fields as signing an event, plus the Manager who will operate it.</summary>
public sealed record ContractDraftCommand(CreateProjectCommand Contract, int ManagerId, string? Note);

public sealed record UploadedFile(string FileName, byte[] Content);

/// <summary>Cash (collected by the accountant) or Bank (transfer checked by hand, screenshot required). The signed contract photo is always required.</summary>
public sealed record ConfirmDepositCommand(string? Method, UploadedFile? SignedContract, UploadedFile? TransferProof, string? Note);

/// <summary>How the customer pays (Cash | CounterTransfer | LaterTransfer). LaterTransfer needs the signed contract photo now.</summary>
public sealed record IssueDepositCommand(string? Option, UploadedFile? SignedContract = null, string? Note = null);

/// <summary>A new way to pay while no money arrived, with the reason; the signed contract when moving to LaterTransfer without one.</summary>
public sealed record ChangeDepositOptionCommand(string? Option, string? Reason, UploadedFile? SignedContract = null);

public sealed record ContractDraftRow(int Id, string Status, string CoupleName, string CustomerEmail, string? CustomerPhone, string HallName, string SlotName,
    DateOnly EventDate, decimal ContractValue, decimal DepositAmount, int ManagerId, string ManagerName, string? PaymentCode, string? PaymentStatus,
    DateTime? HoldUntil, string? ProjectCode, DateTime CreatedAt, string CreatedByName, string? PaymentOption = null, string? CustomerAccountEmail = null);

public sealed record PaymentRequestView(int Id, string Code, string Kind, decimal Amount, string Status, string? BankBin, string? BankName, string? AccountNumber,
    string? AccountHolder, DateTime? HoldUntil, DateTime? IssuedAt, DateTime? PaidAt, string? PaidMethod, string? CollectedByName, string BankVerification,
    string? CancelReason)
{
    /// <summary>SePay QR image while the request waits for its money (amount and transfer code filled in); null otherwise.</summary>
    public string? QrUrl => Status == Domain.Rules.PaymentRequestStatus.Issued ? Domain.Rules.PaymentQrPolicy.SepayImageUrl(BankBin, AccountNumber, Amount, Code) : null;
}

public sealed record PaymentEvidenceView(int Id, string Kind, Guid FileId, string FileName, string ContentType, string UploaderName, DateTime UploadedAt);

/// <summary>TransferDays: days held for a transfer from home (copied at issue, or the policy in force for a draft not issued yet).</summary>
public sealed record ContractDraftDetail(ContractDraftRow Summary, CreateProjectCommand Contract, string? Note, PaymentRequestView? Deposit,
    IReadOnlyList<PaymentEvidenceView> Evidence, string? CancelReason, DateTime? CancelledAt, DateOnly? PriceDay, int TransferDays = 3);

/// <summary>Status: a draft status, or "AwaitingTransfer" (issued, the customer transfers from home).</summary>
public sealed record ContractDraftQuery(string? Search, string? Status, int Page = 1, int PageSize = 20);

/// <summary>A contract made for the customer's account before the event exists (transfer from home), as the customer sees it.</summary>
public sealed record CustomerContractView(int Id, string Status, string? PaymentOption, string CoupleName, string HallName, string SlotName, DateOnly EventDate,
    decimal ContractValue, decimal DepositAmount, int? TableCount, IReadOnlyList<SpecificationLineCommand> Items, PaymentRequestView? Deposit,
    IReadOnlyList<PaymentEvidenceView> Evidence, string? CancelReason, DateTime? CancelledAt, string? ProjectCode, string ManagerName, string Hotline);

/// <summary>A contract handed to the Manager whose deposit is still awaited (read only).</summary>
public sealed record ManagerPendingContractRow(int Id, string CoupleName, string HallName, string SlotName, DateOnly EventDate, decimal ContractValue,
    string? PaymentOption, DateTime? HoldUntil, string? PaymentCode);

public sealed record ContractDraftPage(IReadOnlyList<ContractDraftRow> Items, int Total, int Page, int PageSize);

public sealed record ManagerOption(int Id, string Name, string Email);

/// <summary>Reads of the accountant's contract screens.</summary>
public interface IContractDraftRepository
{
    Task<ContractDraftPage> SearchAsync(ContractDraftQuery query, CancellationToken cancellationToken = default);
    Task<ContractDraftDetail?> GetAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagerOption>> GetActiveManagersAsync(CancellationToken cancellationToken = default);
    /// <summary>Only the drafts whose CustomerUserId is this customer (GBR-12), newest first.</summary>
    Task<IReadOnlyList<CustomerContractView>> GetForCustomerAsync(int customerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagerPendingContractRow>> GetPendingForManagerAsync(int managerId, CancellationToken cancellationToken = default);
}
