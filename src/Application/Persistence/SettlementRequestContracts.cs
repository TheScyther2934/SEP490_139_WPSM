namespace Application.Persistence;

/// <summary>One settlement request (MSKTT) in the Accountant's list.</summary>
public sealed record SettlementRequestRow(int Id, string Code, string Status, decimal Amount, string ProjectCode, string ProjectStatus, string CustomerName,
    DateOnly EventDate, string HallName, string ManagerName, DateTime CreatedAt, DateTime? ApprovedAt, DateTime? PaidAt, string? PaidMethod, DateOnly? DueDate,
    string? CancelReason);

/// <summary>A line of the payment log of the request (who did what, when).</summary>
public sealed record SettlementRequestLogLine(DateTime OccurredAt, string Action, string Message, string ActorName, string ActorRole);

/// <summary>The settlement request with what the Accountant checks before approving: the money, the transfer details, the history.</summary>
public sealed record SettlementRequestDetail(SettlementRequestRow Summary, string? Note, string ReportedByName, string? ApprovedByName, decimal ContractTotal,
    decimal AddonTotal, decimal PaidBefore, string? BankName, string? AccountNumber, string? AccountHolder, string? QrUrl, decimal? ReceivedAmount,
    IReadOnlyList<SettlementRequestLogLine> Logs);

/// <summary>The latest settlement request of an event, for the Manager's and the customer's payment screens; transfer details only once sent.</summary>
public sealed record SettlementRequestBrief(int Id, string Code, string Status, decimal Amount, DateOnly? DueDate, DateTime CreatedAt, DateTime? ApprovedAt,
    DateTime? PaidAt, string? PaidMethod, string? CancelReason, string? BankName, string? AccountNumber, string? AccountHolder, string? QrUrl);

public interface ISettlementRequestReads
{
    Task<IReadOnlyList<SettlementRequestRow>> ListAsync(string? status, string? search, CancellationToken cancellationToken = default);
    Task<SettlementRequestDetail?> GetAsync(int id, CancellationToken cancellationToken = default);
    /// <summary>Scoped like the payment screens: the customer their own event, the Manager an event they operate or watch, office every event.</summary>
    Task<SettlementRequestBrief?> GetLatestForEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default);
    /// <summary>The customer's latest settlement request (their current event).</summary>
    Task<SettlementRequestBrief?> GetLatestForCustomerAsync(int customerId, CancellationToken cancellationToken = default);
}
