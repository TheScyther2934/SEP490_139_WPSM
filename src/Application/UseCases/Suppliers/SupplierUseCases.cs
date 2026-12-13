using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Suppliers;

/// <summary>Data access cho các use case Supplier/SupplierPayment; cài đặt ở Infrastructure. Entity trả về đã tracked.</summary>
public interface ISupplierStore
{
    Task<Supplier?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default);
    void Add(Supplier supplier);
    Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default);
    /// <summary>Sự kiện kèm dòng dịch vụ (SpecItems) và hợp đồng phát sinh đã xác nhận, để kiểm tra dòng chi phí thuộc sự kiện.</summary>
    Task<WeddingProject?> GetEventWithServicesAsync(string projectCode, CancellationToken cancellationToken = default);
    void Add(SupplierPayment payment);
    Task<SupplierPayment?> GetSupplierPaymentAsync(int projectId, int supplierPaymentId, CancellationToken cancellationToken = default);
    /// <summary>Lưu biên nhận chuyển khoản; gọi ngay trước lần lưu cuối của use case.</summary>
    Task<StoredFileView> StoreReceiptAsync(int projectId, string fileName, byte[] content, int uploadedBy, CancellationToken cancellationToken = default);
}

internal static class SupplierViews
{
    public static SupplierView View(Supplier s) => new(s.SupplierId, s.Name, s.Phone, s.ServiceType, s.Status);
}

/// <summary>Use case: Admin thêm nhà cung cấp vào danh mục dùng chung.</summary>
public sealed class CreateSupplier(ISupplierStore store, IUnitOfWork unitOfWork)
{
    public async Task<SupplierView> HandleAsync(SupplierCommand command, int userId, CancellationToken cancellationToken = default)
    {
        var supplier = Supplier.Create(command.Name, command.Phone, command.ServiceType, userId, DateTime.UtcNow);
        store.Add(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SupplierViews.View(supplier);
    }
}

/// <summary>Use case: Admin sửa thông tin nhà cung cấp.</summary>
public sealed class EditSupplier(ISupplierStore store, IUnitOfWork unitOfWork)
{
    public async Task<SupplierView?> HandleAsync(int supplierId, SupplierCommand command, CancellationToken cancellationToken = default)
    {
        var supplier = await store.GetSupplierAsync(supplierId, cancellationToken);
        if (supplier is null) return null;
        supplier.Edit(command.Name, command.Phone, command.ServiceType);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SupplierViews.View(supplier);
    }
}

/// <summary>Use case: Admin đổi trạng thái Active/Inactive của nhà cung cấp.</summary>
public sealed class SetSupplierStatus(ISupplierStore store, IUnitOfWork unitOfWork)
{
    public async Task<SupplierView?> HandleAsync(int supplierId, string status, CancellationToken cancellationToken = default)
    {
        var supplier = await store.GetSupplierAsync(supplierId, cancellationToken);
        if (supplier is null) return null;
        supplier.SetStatus(status);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return SupplierViews.View(supplier);
    }
}

/// <summary>Use case: Manager ghi nhận một khoản cần trả nhà cung cấp cho một dòng dịch vụ của sự kiện (Due).</summary>
public sealed class CreateSupplierPaymentDue(ISupplierStore store, ISupplierPaymentRepository reads, IUnitOfWork unitOfWork)
{
    public async Task<SupplierPaymentView> HandleAsync(string projectCode, int userId, SupplierPaymentCommand command, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventWithServicesAsync(projectCode, cancellationToken) ?? throw new KeyNotFoundException("Không tìm thấy sự kiện.");
        var supplier = await store.GetSupplierAsync(command.SupplierId, cancellationToken)
            ?? throw new BusinessRuleException("Không tìm thấy nhà cung cấp.");
        if (supplier.Status != "Active") throw new BusinessRuleException("Nhà cung cấp đang ngừng hoạt động.");
        // Id dương là SpecItem, id âm là AddonContractItem (cùng quy ước BeoRepository/AddSupplierEvidence dùng cho dòng dịch vụ, I-044).
        int? specItemId = command.SpecItemId is int raw && raw > 0 ? raw : null;
        int? addonItemId = command.SpecItemId is int raw2 && raw2 < 0 ? -raw2 : null;
        var lineBelongsToEvent = (specItemId is int s && project.SpecItems.Any(x => x.SpecItemId == s))
            || (addonItemId is int a && project.AddonContracts.Any(c => c.Status == AddonContractPolicy.Confirmed && c.Items.Any(i => i.AddonItemId == a)));
        if (!lineBelongsToEvent) throw new BusinessRuleException("Dòng dịch vụ không thuộc sự kiện này.");
        var payment = SupplierPayment.CreateDue(project.ProjectId, command.SupplierId, specItemId, addonItemId, command.Description, command.Amount, userId, DateTime.UtcNow);
        store.Add(payment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.ListPaymentsAsync(projectCode, cancellationToken)).Single(p => p.Id == payment.SupplierPaymentId);
    }
}

/// <summary>Use case: Kế toán xác nhận đã chi tiền mặt cho nhà cung cấp (Admin chỉ xem).</summary>
public sealed class PaySupplierPaymentCash(ISupplierStore store, ISupplierPaymentRepository reads, IUnitOfWork unitOfWork)
{
    public async Task<SupplierPaymentView?> HandleAsync(string projectCode, int userId, int supplierPaymentId, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return null;
        var payment = await store.GetSupplierPaymentAsync(project.ProjectId, supplierPaymentId, cancellationToken);
        if (payment is null) return null;
        payment.PayCash(userId, VietnamTime.GetVietnamToday());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.ListPaymentsAsync(projectCode, cancellationToken)).Single(p => p.Id == payment.SupplierPaymentId);
    }
}

/// <summary>Use case: Kế toán xác nhận đã chi chuyển khoản cho nhà cung cấp (Admin chỉ xem) (bắt buộc kèm biên nhận).</summary>
public sealed class PaySupplierPaymentBank(ISupplierStore store, ISupplierPaymentRepository reads, IUnitOfWork unitOfWork)
{
    public async Task<SupplierPaymentView?> HandleAsync(string projectCode, int userId, int supplierPaymentId,
        byte[] content, string fileName, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return null;
        var payment = await store.GetSupplierPaymentAsync(project.ProjectId, supplierPaymentId, cancellationToken);
        if (payment is null) return null;
        var receipt = await store.StoreReceiptAsync(project.ProjectId, fileName, content, userId, cancellationToken);
        payment.PayBank(receipt.StorageKey, receipt.OriginalName, receipt.ContentType, userId, VietnamTime.GetVietnamToday());
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reads.ListPaymentsAsync(projectCode, cancellationToken)).Single(p => p.Id == payment.SupplierPaymentId);
    }
}
