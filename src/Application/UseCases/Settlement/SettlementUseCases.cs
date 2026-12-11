using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Settlement;

/// <summary>A receipt file once stored (Cloudinary): the database keeps its key, not its bytes.</summary>
public sealed record StoredReceipt(string Key, string Name, string ContentType);

/// <summary>Data access for the settlement use cases; implemented in Infrastructure. Entities come back tracked.</summary>
public interface ISettlementStore
{
    /// <summary>The event with its customer, operator, hall, slot and payments, within the caller's scope; null otherwise.</summary>
    Task<WeddingProject?> GetEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default);
    Task<decimal> GetConfirmedAddonTotalAsync(int projectId, CancellationToken cancellationToken = default);
    /// <summary>The settlement invoice of the event (and its due payment row), staged when the Accountant approves the settlement request.</summary>
    Task<SettlementInvoice> StageInvoiceAsync(WeddingProject project, int? issuedBy, CancellationToken cancellationToken = default);
    void Add(Payment payment);
}

/// <summary>The settlement receipt PDF (generated and stored in Infrastructure).</summary>
public interface ISettlementDocuments
{
    Task StoreSettlementReceiptAsync(WeddingProject project, int managerId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The settlement receipt PDF including the settlement being paid now (its row is still due), stored as a file of the event. Saves its own
    /// row: call before the settlement row becomes paid, so CK_Payment_Paid finds the receipt on the first save.
    /// </summary>
    Task<StoredReceipt> StorePaidSettlementReceiptAsync(WeddingProject project, int recordedBy, decimal amount, string method, DateOnly paidDate,
        CancellationToken cancellationToken = default);
}

/// <summary>Use case (M-12, Accountant): the settlement receipt when nothing is left to pay (no settlement request needed); the event becomes settled.</summary>
public sealed class IssueSettlementReceipt(ISettlementStore store, ISettlementDocuments documents, IManagerPaymentRepository reads, IEventMessages events,
    IUnitOfWork unitOfWork)
{
    public async Task<FinalSettlementReceiptView?> HandleAsync(string projectCode, int managerId, string role, CancellationToken cancellationToken = default)
    {
        var project = await store.GetEventAsync(projectCode, managerId, role, cancellationToken);
        if (project is null) return null;
        var addonTotal = await store.GetConfirmedAddonTotalAsync(project.ProjectId, cancellationToken);
        SettlementPolicy.EnsureCanIssueReceipt(PaymentCalculator.IsEventCompleted(project.EventDate, project.Status, VietnamTime.GetVietnamToday()),
            SettlementPolicy.Outstanding(project.CurrentTotal, addonTotal, project.Payments.Select(p => (p.Status, p.Amount))));

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var cancelledAddons = project.CancelPendingAddons(AddonContractPolicy.CancelledOnSettlementReason, DateTime.UtcNow);
        await documents.StoreSettlementReceiptAsync(project, managerId, cancellationToken);
        project.MarkSettled();
        var party = new EventParty(project.ProjectId, project.ProjectCode, project.Status, project.EventDate,
            project.CustomerId, project.Customer.FullName, project.Customer.Email);
        foreach (var addon in cancelledAddons)
            await events.AddonCancelledAsync(party, addon.AddonCode, addon.CancelReason!, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await reads.GetSettlementReceiptAsync(projectCode, managerId, role, cancellationToken);
    }
}
