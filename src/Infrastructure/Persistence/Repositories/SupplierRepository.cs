using Application.Persistence;
using Application.UseCases.Suppliers;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Danh mục nhà cung cấp, chi phí trả nhà cung cấp theo dòng dịch vụ và báo cáo lợi nhuận của sự kiện.</summary>
public sealed class SupplierRepository(WpsmDbContext db, IFileService files) : ISupplierStore, ISupplierRepository, ISupplierPaymentRepository
{
    // ISupplierStore (ghi, dùng bởi use case) ----------------------------------------------------------------

    public Task<Supplier?> GetSupplierAsync(int supplierId, CancellationToken cancellationToken = default) =>
        db.Suppliers.FirstOrDefaultAsync(x => x.SupplierId == supplierId, cancellationToken);

    public void Add(Supplier supplier) => db.Suppliers.Add(supplier);

    public Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default) =>
        db.WeddingProjects.FirstOrDefaultAsync(x => x.ProjectCode == projectCode, cancellationToken);

    public Task<WeddingProject?> GetEventWithServicesAsync(string projectCode, CancellationToken cancellationToken = default) =>
        db.WeddingProjects.Include(x => x.SpecItems).Include(x => x.AddonContracts).ThenInclude(a => a.Items).AsSplitQuery()
            .FirstOrDefaultAsync(x => x.ProjectCode == projectCode, cancellationToken);

    public void Add(SupplierPayment payment) => db.SupplierPayments.Add(payment);

    public Task<SupplierPayment?> GetSupplierPaymentAsync(int projectId, int supplierPaymentId, CancellationToken cancellationToken = default) =>
        db.SupplierPayments.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.SupplierPaymentId == supplierPaymentId, cancellationToken);

    public async Task<StoredFileView> StoreReceiptAsync(int projectId, string fileName, byte[] content, int uploadedBy, CancellationToken cancellationToken = default) =>
        await files.StoreAsync(projectId, "SupplierReceipt", fileName, content, uploadedBy, cancellationToken);

    // ISupplierRepository (đọc danh mục) ---------------------------------------------------------------------

    public async Task<IReadOnlyList<SupplierView>> ListAsync(string? status, CancellationToken cancellationToken = default) =>
        await db.Suppliers.AsNoTracking().Where(s => status == null || s.Status == status).OrderBy(s => s.Name)
            .Select(s => new SupplierView(s.SupplierId, s.Name, s.Phone, s.ServiceType, s.Status))
            .ToListAsync(cancellationToken);

    // ISupplierPaymentRepository (đọc chi phí nhà cung cấp theo sự kiện, báo cáo lợi nhuận) ------------------

    public async Task<IReadOnlyList<SupplierPaymentView>> ListPaymentsAsync(string eventCode, CancellationToken cancellationToken = default)
    {
        var rows = await db.SupplierPayments.AsNoTracking().Where(p => p.Project.ProjectCode == eventCode)
            .Include(p => p.Supplier).Include(p => p.SpecItem).Include(p => p.AddonItem)
            .Include(p => p.CreatedByNavigation).Include(p => p.RecordedByNavigation)
            .OrderByDescending(p => p.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(p => new SupplierPaymentView(p.SupplierPaymentId, p.SupplierId, p.Supplier.Name, p.Supplier.ServiceType,
            p.SpecItemId, p.AddonItemId, p.SpecItem?.Description ?? p.AddonItem?.Description ?? "", p.Description, p.Amount, p.Status,
            p.PaymentMethod, p.ReceiptFileName, p.PaidDate, p.CreatedByNavigation.FullName, p.CreatedAt, p.RecordedByNavigation?.FullName))
            .ToList();
    }

    public async Task<IReadOnlyList<SupplierPaymentListItemView>> ListAllAsync(string? status, string? search, CancellationToken cancellationToken = default)
    {
        // Filter on the entity before projecting (L-21).
        var query = db.SupplierPayments.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(p => p.Status == status.Trim());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(p => EF.Functions.ILike(p.Project.ProjectCode, term) || EF.Functions.ILike(p.Project.Customer.FullName, term)
                || EF.Functions.ILike(p.Supplier.Name, term));
        }
        var rows = await query.Include(p => p.Project).ThenInclude(pr => pr.Customer).Include(p => p.Project).ThenInclude(pr => pr.Manager)
            .Include(p => p.Supplier).Include(p => p.SpecItem).Include(p => p.AddonItem).AsSplitQuery()
            .OrderByDescending(p => p.CreatedAt).Take(300).ToListAsync(cancellationToken);
        return rows.Select(p => new SupplierPaymentListItemView(p.SupplierPaymentId, p.Project.ProjectCode, p.Project.Customer.FullName, p.Project.Manager.FullName,
            p.SupplierId, p.Supplier.Name, p.Supplier.ServiceType, p.SpecItem?.Description ?? p.AddonItem?.Description ?? "", p.Description, p.Amount, p.Status,
            p.PaymentMethod, p.PaidDate, p.CreatedAt)).ToList();
    }

    public async Task<EventProfitView?> GetProfitAsync(string eventCode, CancellationToken cancellationToken = default)
    {
        var project = await db.WeddingProjects.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectCode == eventCode, cancellationToken);
        if (project is null) return null;
        var addonTotal = await EventFlowSupport.ConfirmedAddonTotalAsync(db, project.ProjectId, cancellationToken);
        var costs = await db.SupplierPayments.AsNoTracking().Where(p => p.ProjectId == project.ProjectId)
            .GroupBy(p => p.Status).Select(g => new { g.Key, Total = g.Sum(p => p.Amount) }).ToListAsync(cancellationToken);
        var paid = costs.FirstOrDefault(c => c.Key == "Paid")?.Total ?? 0m;
        var due = costs.FirstOrDefault(c => c.Key == "Due")?.Total ?? 0m;
        var revenue = project.CurrentTotal + addonTotal;
        return new EventProfitView(revenue, project.CurrentTotal, addonTotal, paid + due, paid, due, revenue - (paid + due));
    }

    public async Task<(byte[] Content, string ContentType, string FileName)?> GetReceiptAsync(string eventCode, int supplierPaymentId, CancellationToken cancellationToken = default)
    {
        var payment = await db.SupplierPayments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Project.ProjectCode == eventCode && p.SupplierPaymentId == supplierPaymentId, cancellationToken);
        if (payment?.ReceiptFilePath is not { Length: > 0 } key) return null;
        var content = await files.ReadAsync(key, cancellationToken);
        if (content is null) return null;
        return (content, payment.ReceiptContentType ?? "application/octet-stream", payment.ReceiptFileName ?? "bien-nhan");
    }
}
