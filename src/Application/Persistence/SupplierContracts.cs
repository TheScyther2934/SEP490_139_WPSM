namespace Application.Persistence;

// Danh mục nhà cung cấp (Supplier), chi phí trả nhà cung cấp theo dòng dịch vụ (SupplierPayment)
// và báo cáo lợi nhuận dự kiến của một sự kiện (doanh thu - chi phí nhà cung cấp).

public sealed record SupplierView(int Id, string Name, string? Phone, string ServiceType, string Status);
public sealed record SupplierCommand(string Name, string? Phone, string ServiceType);

public sealed record SupplierPaymentView(int Id, int SupplierId, string SupplierName, string ServiceType, int? SpecItemId, int? AddonItemId,
    string LineLabel, string Description, decimal Amount, string Status, string? PaymentMethod, string? ReceiptFileName,
    DateOnly? PaidDate, string CreatedBy, DateTime CreatedAt, string? RecordedBy);
public sealed record SupplierPaymentCommand(int SupplierId, int? SpecItemId, string Description, decimal Amount);

/// <summary>One row of the cross-event "Chi phí nhà cung cấp" list (Admin reads, Accountant also pays): same fields as
/// <see cref="SupplierPaymentView"/> plus which event it belongs to, so the client can call the per-event pay-cash/pay-bank
/// routes without a separate lookup.</summary>
public sealed record SupplierPaymentListItemView(int Id, string ProjectCode, string CustomerName, string ManagerName, int SupplierId, string SupplierName,
    string ServiceType, string LineLabel, string Description, decimal Amount, string Status, string? PaymentMethod, DateOnly? PaidDate, DateTime CreatedAt);

/// <summary>Doanh thu - chi phí nhà cung cấp của một sự kiện; tách rõ phần đã chi và còn phải chi (I-044/I-046: tránh mỗi màn tự tính).</summary>
public sealed record EventProfitView(decimal Revenue, decimal ContractValue, decimal ConfirmedAddonTotal,
    decimal SupplierCostTotal, decimal SupplierCostPaid, decimal SupplierCostDue, decimal ExpectedProfit);

public interface ISupplierRepository
{
    Task<IReadOnlyList<SupplierView>> ListAsync(string? status, CancellationToken cancellationToken = default);
}

public interface ISupplierPaymentRepository
{
    Task<IReadOnlyList<SupplierPaymentView>> ListPaymentsAsync(string eventCode, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupplierPaymentListItemView>> ListAllAsync(string? status, string? search, CancellationToken cancellationToken = default);
    Task<EventProfitView?> GetProfitAsync(string eventCode, CancellationToken cancellationToken = default);
    Task<(byte[] Content, string ContentType, string FileName)?> GetReceiptAsync(string eventCode, int supplierPaymentId, CancellationToken cancellationToken = default);
}
