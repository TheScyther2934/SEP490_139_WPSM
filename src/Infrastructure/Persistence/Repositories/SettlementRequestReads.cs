using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Reads of the settlement requests (MSKTT): the Accountant's list and detail, the event's latest request for the payment screens.</summary>
public sealed class SettlementRequestReads(WpsmDbContext db) : ISettlementRequestReads
{
    private IQueryable<PaymentRequest> Settlements() =>
        db.PaymentRequests.AsNoTracking().Where(r => r.Kind == PaymentKinds.Settlement && r.ProjectId != null);

    private static SettlementRequestRow Row(PaymentRequest r) =>
        new(r.PaymentRequestId, r.Code, r.Status, r.Amount, r.Project!.ProjectCode, r.Project.Status, r.Project.Customer.FullName, r.Project.EventDate,
            r.Project.Hall.Name, r.Project.Manager.FullName, r.CreatedAt, r.ApprovedAt, r.PaidAt, r.PaidMethod, r.DueDate, r.CancelReason);

    private static string? Qr(PaymentRequest r) =>
        r.Status == PaymentRequestStatus.Issued && r.AccountNumber is not null ? PaymentQrPolicy.SepayImageUrl(r.BankBin, r.AccountNumber, r.Amount, r.Code) : null;

    public async Task<IReadOnlyList<SettlementRequestRow>> ListAsync(string? status, string? search, CancellationToken cancellationToken = default)
    {
        // Filter on the entity before projecting (L-21).
        var query = Settlements();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(r => r.Status == status.Trim());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(r => EF.Functions.ILike(r.Code, term) || EF.Functions.ILike(r.Project!.ProjectCode, term)
                || EF.Functions.ILike(r.Project.Customer.FullName, term));
        }
        var rows = await query.Include(r => r.Project!).ThenInclude(p => p.Customer).Include(r => r.Project!).ThenInclude(p => p.Hall)
            .Include(r => r.Project!).ThenInclude(p => p.Manager)
            .OrderBy(r => r.Status == PaymentRequestStatus.Draft ? 0 : r.Status == PaymentRequestStatus.Issued ? 1 : 2).ThenByDescending(r => r.CreatedAt)
            .Take(300).ToListAsync(cancellationToken);
        return rows.Select(Row).ToList();
    }

    public async Task<SettlementRequestDetail?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var r = await Settlements().Where(x => x.PaymentRequestId == id)
            .Include(x => x.Project!).ThenInclude(p => p.Customer).Include(x => x.Project!).ThenInclude(p => p.Hall)
            .Include(x => x.Project!).ThenInclude(p => p.Manager).Include(x => x.Project!).ThenInclude(p => p.Payments)
            .FirstOrDefaultAsync(cancellationToken);
        if (r?.Project is not { } project) return null;
        var names = await db.Users.AsNoTracking().Where(u => u.UserId == r.CreatedBy || u.UserId == r.ApprovedBy)
            .ToDictionaryAsync(u => u.UserId, u => u.FullName, cancellationToken);
        var addonTotal = await EventFlowSupport.ConfirmedAddonTotalAsync(db, project.ProjectId, cancellationToken);
        var paidBefore = project.Payments.Where(p => p.Status == "Paid" && p.PaymentType != PaymentKinds.Settlement).Sum(p => p.Amount ?? 0m);
        var logs = await db.PaymentLogs.AsNoTracking().Where(l => l.PaymentRequestId == id).OrderBy(l => l.OccurredAt).ThenBy(l => l.PaymentLogId)
            .Select(l => new SettlementRequestLogLine(l.OccurredAt, l.Action, l.Message, l.ActorName, l.ActorRole)).ToListAsync(cancellationToken);
        return new SettlementRequestDetail(Row(r), r.Note, names.GetValueOrDefault(r.CreatedBy, ""), r.ApprovedBy is { } a ? names.GetValueOrDefault(a) : null,
            project.CurrentTotal, addonTotal, paidBefore, r.BankName, r.AccountNumber, r.AccountHolder, Qr(r), r.ReceivedAmount, logs);
    }

    private static SettlementRequestBrief Brief(PaymentRequest r)
    {
        var sent = r.Status is PaymentRequestStatus.Issued or PaymentRequestStatus.Paid;
        return new SettlementRequestBrief(r.PaymentRequestId, r.Code, r.Status, r.Amount, r.DueDate, r.CreatedAt, r.ApprovedAt, r.PaidAt, r.PaidMethod, r.CancelReason,
            sent ? r.BankName : null, sent ? r.AccountNumber : null, sent ? r.AccountHolder : null, Qr(r));
    }

    public async Task<SettlementRequestBrief?> GetLatestForEventAsync(string projectCode, int userId, string role, CancellationToken cancellationToken = default)
    {
        var query = Settlements().Where(r => r.Project!.ProjectCode == projectCode.Trim());
        if (role == AccountPolicy.Customer) query = query.Where(r => r.Project!.CustomerId == userId);
        else if (role == AccountPolicy.Manager)
            query = query.Where(r => r.Project!.ManagerId == userId || r.Project.ProjectManagers.Any(pm => pm.ManagerId == userId && pm.RemovedAt == null));
        var request = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.PaymentRequestId).FirstOrDefaultAsync(cancellationToken);
        // The customer only sees a request once the Accountant sent it.
        if (request is null || role == AccountPolicy.Customer && request.Status is PaymentRequestStatus.Draft or PaymentRequestStatus.Cancelled) return null;
        return Brief(request);
    }

    public async Task<SettlementRequestBrief?> GetLatestForCustomerAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var request = await Settlements().Where(r => r.Project!.CustomerId == customerId
                && (r.Status == PaymentRequestStatus.Issued || r.Status == PaymentRequestStatus.Paid))
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.PaymentRequestId).FirstOrDefaultAsync(cancellationToken);
        return request is null ? null : Brief(request);
    }
}
