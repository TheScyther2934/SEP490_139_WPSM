using Microsoft.EntityFrameworkCore;
using Application.Persistence;
using Application.UseCases.Settlement;
using Domain.Entities;
using Domain.Services;
using Infrastructure.Files;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;

namespace Infrastructure.UseCases;

/// <summary>Settlement data for the use cases: the event in the caller's scope, the invoice and its due payment row.</summary>
public sealed class SettlementStore(WpsmDbContext db, IFileService files) : ISettlementStore
{
    public Task<WeddingProject?> GetEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default) =>
        ManagerPaymentRepository.ScopedProjects(db, projectCode, userId, role).Include(p => p.AddonContracts).FirstOrDefaultAsync(cancellationToken);

    public Task<decimal> GetConfirmedAddonTotalAsync(int projectId, CancellationToken cancellationToken = default) =>
        EventFlowSupport.ConfirmedAddonTotalAsync(db, projectId, cancellationToken);

    public async Task<SettlementInvoice> StageInvoiceAsync(WeddingProject project, int? issuedBy, CancellationToken cancellationToken = default) =>
        await EventFlowSupport.IssueInvoiceAsync(db, project, issuedBy, await EventFlowSupport.LoadEventPolicyAsync(db, project.ProjectId, cancellationToken), cancellationToken);

    public void Add(Payment payment) => db.Payments.Add(payment);
}

/// <summary>The settlement receipt PDF of an event, generated from what was paid and stored like every file.</summary>
public sealed class SettlementDocuments(WpsmDbContext db, IFileService files) : ISettlementDocuments
{
    public async Task StoreSettlementReceiptAsync(WeddingProject project, int managerId, CancellationToken cancellationToken = default)
    {
        var managerName = (await db.Users.FindAsync([managerId], cancellationToken))?.FullName ?? "Ban quản lý tiệc cưới";
        var money = await ManagerPaymentRepository.ComputeMoneyAsync(db, project, cancellationToken);
        var pdf = ReceiptPdfGenerator.GenerateFinalSettlementReceiptPdf(ManagerPaymentRepository.BuildPdfModel(project, money, managerName, DateTime.UtcNow));
        await files.StoreAsync(project.ProjectId, "SettlementReceipt", $"Bien_nhan_tat_toan_{project.ProjectCode}.pdf", pdf, managerId, cancellationToken);
    }

    public async Task<StoredReceipt> StorePaidSettlementReceiptAsync(WeddingProject project, int recordedBy, decimal amount, string method, DateOnly paidDate,
        CancellationToken cancellationToken = default)
    {
        var recorder = (await db.Users.FindAsync([recordedBy], cancellationToken))?.FullName ?? "Kế toán";
        var money = await ManagerPaymentRepository.ComputeMoneyAsync(db, project, cancellationToken);
        var model = ManagerPaymentRepository.BuildPdfModel(project, money, project.Manager?.FullName ?? recorder, DateTime.UtcNow);
        // The settlement row is still due: add the payment being recorded now.
        model = model with
        {
            TotalAmountPaid = model.TotalAmountPaid + amount,
            Payments = [.. model.Payments, (PaymentKinds.Label(PaymentKinds.Settlement), paidDate, method, amount, recorder)]
        };
        var file = await files.StoreAsync(project.ProjectId, "SettlementReceipt", $"Bien_nhan_tat_toan_{project.ProjectCode}.pdf",
            ReceiptPdfGenerator.GenerateFinalSettlementReceiptPdf(model), recordedBy, cancellationToken);
        return new StoredReceipt(file.StorageKey, file.OriginalName, file.ContentType);
    }
}
