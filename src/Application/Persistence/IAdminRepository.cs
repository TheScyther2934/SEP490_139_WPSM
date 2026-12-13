namespace Application.Persistence;

public sealed record OverdueAlertView(
    int TaskId,
    string ProjectCode,
    string TaskName,
    DateTime Deadline,
    int OverdueMinutes,
    string Status = "Overdue",
    string? Hall = null,
    DateOnly? EventDate = null,
    string? CustomerName = null,
    string? ManagerName = null);
public sealed record ProofPhotoView(int PhotoId, string ProjectCode, string HallName, string TaskName, string TaskStatus, string UploaderName, DateTime UploadedAt)
{
    /// <summary>Signed, short-lived URL filled in by the API layer (img tags cannot send a Bearer token).</summary>
    public string ImageUrl { get; init; } = "";
}
public sealed record PhotoAuditView(int PhotoId, string ProjectCode, string HallName, string SlotName, string TaskName, DateTime Deadline, DateTime UploadedAt, bool IsLate, string UploaderName)
{
    public string ImageUrl { get; init; } = "";
}
public sealed record PhotoFeedFilter(string? ProjectCode, int? HallId, string? TaskStatus, DateOnly? Date);
public sealed record AdminDashboardView(int UpcomingEvents, decimal HallUtilization, decimal NetRevenueThisMonth, int PendingAddons, int OverdueTasks, int EscalatedComplaints,
    IReadOnlyList<OverdueAlertView> OverdueAlerts);

public sealed record HallUtilizationRow(string Hall, int Available, int Booked, decimal Utilization);
// SupplierCost/NetProfit: Paid + Due (dự kiến), cùng công thức EventProfitView.ExpectedProfit dùng cho một sự kiện (L-39),
// tính theo ngày cưới như ContractValue/AddonValue, không chặn ở 0 (lỗ thật phải hiện số âm).
public sealed record NetRevenueRow(string Month, decimal ContractValue, decimal AddonValue, decimal Received, decimal Outstanding, decimal SupplierCost, decimal NetProfit);
public sealed record AddonStatusRow(string Status, int Count, decimal Amount);
public sealed record EventStatusCount(string Status, int Count);
public sealed record AdminReportView(DateOnly From, DateOnly To, decimal Utilization, decimal NetRevenue, int AddonsConfirmed, decimal NetProfit,
    IReadOnlyList<HallUtilizationRow> Halls, IReadOnlyList<NetRevenueRow> Revenue, IReadOnlyList<AddonStatusRow> AddonsByStatus, IReadOnlyList<EventStatusCount> EventsByStatus);

// A-11 by customer: the events held in the range (not cancelled) grouped by customer. Received is everything paid for those events,
// whenever it was paid, so Outstanding = contract + confirmed addons − received (never below 0).
public sealed record CustomerRevenueEventView(string ProjectCode, string Hall, string Slot, DateOnly EventDate, string Status,
    decimal ContractValue, decimal AddonValue, decimal Received, decimal Outstanding);
public sealed record CustomerRevenuePaymentView(string ProjectCode, string Type, string? Method, decimal Amount, DateOnly? PaidDate, string? RecordedBy);
public sealed record CustomerRevenueRow(int CustomerId, string CustomerName, string? Phone, string Email,
    decimal ContractValue, decimal AddonValue, decimal Received, decimal Outstanding,
    IReadOnlyList<CustomerRevenueEventView> Events, IReadOnlyList<CustomerRevenuePaymentView> Payments);

public sealed record EscalatedComplaintView(int ComplaintId, string Code, string ProjectCode, string Description, string? ManagerNote, DateTime? EscalatedAt, int BeoVersion, int PhotoCount);

// ── A-18 Special Exception Requests (UC-47) ──────────────────────────────────
// An unresolvable resource conflict (FE-07) escalated by an operator. The Admin decides with a mandatory note.

public sealed record ExceptionClashingView(string ProjectCode, string CoupleName, DateTime StartTime, DateTime EndTime, int Quantity, string Status);

public sealed record ExceptionResourceContextView(
    int AllocationId,
    string ResourceName,
    string ResourceTypeLabel,
    int Quantity,
    int TotalQuantity,
    string HallName,
    DateTime StartTime,
    DateTime EndTime,
    int OtherQuantity,
    int Shortage,
    IReadOnlyList<ExceptionClashingView> Clashing);

public sealed record ExceptionRequestView(
    int Id,
    string Code,
    string SourceType,          // "ResourceConflict"
    string Status,              // "Pending" | "Approved" | "Rejected"
    string ProjectCode,
    string ProjectCouple,
    string HallName,
    string RequestedByName,
    DateTime CreatedAt,
    string Note,                // the Manager's justification
    string? DecisionNote,
    string? DecidedByName,
    DateTime? DecidedAt,
    ExceptionResourceContextView? Resource);

public sealed record ExceptionQueueSummaryView(int Pending, int Approved, int Rejected, int? OldestPendingHours);

public sealed record ExceptionQueueView(IReadOnlyList<ExceptionRequestView> Items, ExceptionQueueSummaryView Summary);

/// <summary>Admin screens A-01, A-09..A-18. Admins see aggregates and escalations only (GBR-12).</summary>
public interface IAdminRepository
{
    Task<AdminDashboardView> GetDashboardAsync(CancellationToken cancellationToken = default);
    Task<AdminReportView> GetReportAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    /// <summary>A-11 by customer, largest outstanding first. Same events as the monthly net revenue rows.</summary>
    Task<IReadOnlyList<CustomerRevenueRow>> GetRevenueByCustomerAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ProofPhotoView>> GetPhotosAsync(PhotoFeedFilter filter, CancellationToken cancellationToken = default);
    Task<PhotoAuditView?> GetPhotoAsync(int photoId, CancellationToken cancellationToken = default);
    /// <summary>Where a proof file is stored (key, type, name) to serve it.</summary>
    Task<StoredFileRef?> GetPhotoFileAsync(int photoId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OverdueAlertView>> GetOverdueAlertsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<EscalatedComplaintView>> GetEscalatedComplaintsAsync(CancellationToken cancellationToken = default);
    /// <summary>A-18 queue. The decision (UC-47) is the DecideExceptionRequest use case.</summary>
    Task<ExceptionQueueView> GetExceptionRequestsAsync(CancellationToken cancellationToken = default);
}
