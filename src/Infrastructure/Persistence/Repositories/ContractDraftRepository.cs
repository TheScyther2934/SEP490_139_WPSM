using System.Text.Json;
using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>
/// Contract screens (read): the accountant's drafts with their deposit request, detail with evidence, active Managers for the picker; the
/// customer's contracts awaiting the deposit (transfer from home); the Manager's contracts awaiting the deposit.
/// </summary>
public sealed class ContractDraftRepository(WpsmDbContext db) : IContractDraftRepository
{
    /// <summary>Filter value of the list: issued, the customer transfers from home.</summary>
    public const string AwaitingTransfer = "AwaitingTransfer";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private IQueryable<ContractDraftRow> Rows(IQueryable<ContractDraft> source) =>
        source.Select(d => new ContractDraftRow(d.ContractDraftId, d.Status, d.CoupleName, d.CustomerEmail, d.CustomerPhone, d.Hall.Name, d.Slot.SlotName, d.EventDate,
            d.ContractValue, d.DepositAmount, d.ManagerId, d.Manager.FullName,
            db.PaymentRequests.Where(r => r.ContractDraftId == d.ContractDraftId).OrderByDescending(r => r.PaymentRequestId).Select(r => r.Code).FirstOrDefault(),
            db.PaymentRequests.Where(r => r.ContractDraftId == d.ContractDraftId).OrderByDescending(r => r.PaymentRequestId).Select(r => r.Status).FirstOrDefault(),
            d.HoldUntil == null ? null : DateTime.SpecifyKind(d.HoldUntil.Value, DateTimeKind.Utc),
            d.Project == null ? null : d.Project.ProjectCode,
            DateTime.SpecifyKind(d.CreatedAt, DateTimeKind.Utc),
            db.Users.Where(u => u.UserId == d.CreatedBy).Select(u => u.FullName).FirstOrDefault() ?? "",
            d.PaymentOption,
            d.Customer == null ? null : d.Customer.Email));

    public async Task<ContractDraftPage> SearchAsync(ContractDraftQuery query, CancellationToken cancellationToken = default)
    {
        var drafts = db.ContractDrafts.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var like = SqlLike.Contains(query.Search.Trim());
            drafts = drafts.Where(d => EF.Functions.ILike(d.CoupleName, like) || EF.Functions.ILike(d.CustomerEmail, like)
                || (d.CustomerPhone != null && EF.Functions.ILike(d.CustomerPhone, like))
                || db.PaymentRequests.Any(r => r.ContractDraftId == d.ContractDraftId && EF.Functions.ILike(r.Code, like))
                || (d.Project != null && EF.Functions.ILike(d.Project.ProjectCode, like)));
        }
        if (query.Status == AwaitingTransfer)
            drafts = drafts.Where(d => d.Status == ContractDraftStatus.Issued && d.PaymentOption == DepositOptions.LaterTransfer);
        else if (!string.IsNullOrWhiteSpace(query.Status)) drafts = drafts.Where(d => d.Status == query.Status);
        var pageSize = Math.Clamp(query.PageSize, 10, 100);
        var total = await drafts.CountAsync(cancellationToken);
        var page = Math.Clamp(query.Page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        // Order and page on the entity, project last (L-21). Waiting transfers: the nearest deadline first.
        var ordered = query.Status == AwaitingTransfer
            ? drafts.OrderBy(d => d.HoldUntil).ThenBy(d => d.ContractDraftId)
            : drafts.OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.ContractDraftId);
        var items = await Rows(ordered.Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(cancellationToken);
        return new ContractDraftPage(items, total, page, pageSize);
    }

    private Task<PaymentRequestView?> DepositAsync(int draftId, CancellationToken cancellationToken) =>
        db.PaymentRequests.AsNoTracking().Where(r => r.ContractDraftId == draftId).OrderByDescending(r => r.PaymentRequestId)
            .Select(r => new PaymentRequestView(r.PaymentRequestId, r.Code, r.Kind, r.Amount, r.Status, r.BankBin, r.BankName, r.AccountNumber, r.AccountHolder,
                r.HoldUntil == null ? null : DateTime.SpecifyKind(r.HoldUntil.Value, DateTimeKind.Utc),
                r.IssuedAt == null ? null : DateTime.SpecifyKind(r.IssuedAt.Value, DateTimeKind.Utc),
                r.PaidAt == null ? null : DateTime.SpecifyKind(r.PaidAt.Value, DateTimeKind.Utc),
                r.PaidMethod, db.Users.Where(u => u.UserId == r.CollectedBy).Select(u => u.FullName).FirstOrDefault(), r.BankVerification, r.CancelReason))
            .FirstOrDefaultAsync(cancellationToken);

    private async Task<IReadOnlyList<PaymentEvidenceView>> EvidenceAsync(int? paymentRequestId, CancellationToken cancellationToken) =>
        paymentRequestId is null ? [] : await db.PaymentEvidences.AsNoTracking().Where(e => e.PaymentRequestId == paymentRequestId).OrderBy(e => e.PaymentEvidenceId)
            .Select(e => new PaymentEvidenceView(e.PaymentEvidenceId, e.Kind, e.FileId, e.File.OriginalName, e.File.ContentType, e.UploaderName,
                DateTime.SpecifyKind(e.UploadedAt, DateTimeKind.Utc)))
            .ToListAsync(cancellationToken);

    public async Task<ContractDraftDetail?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var summary = await Rows(db.ContractDrafts.AsNoTracking().Where(d => d.ContractDraftId == id)).SingleOrDefaultAsync(cancellationToken);
        if (summary is null) return null;
        var draft = await db.ContractDrafts.AsNoTracking().Where(d => d.ContractDraftId == id)
            .Select(d => new { d.Payload, d.Note, d.CancelReason, d.CancelledAt, d.PriceDay, d.TransferDays }).SingleAsync(cancellationToken);
        var deposit = await DepositAsync(id, cancellationToken);
        var evidence = await EvidenceAsync(deposit?.Id, cancellationToken);
        var transferDays = draft.TransferDays ?? (await EventFlowSupport.LoadPolicyVersionAsync(db, VietnamTime.GetVietnamToday(), cancellationToken)).Policy.DepositTransferDays;
        var contract = JsonSerializer.Deserialize<CreateProjectCommand>(draft.Payload, Json)!;
        return new ContractDraftDetail(summary, contract, draft.Note, deposit, evidence, draft.CancelReason,
            draft.CancelledAt == null ? null : DateTime.SpecifyKind(draft.CancelledAt.Value, DateTimeKind.Utc), draft.PriceDay, transferDays);
    }

    public async Task<IReadOnlyList<ManagerOption>> GetActiveManagersAsync(CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking().Where(u => u.Role == "Manager" && u.Status == "Active").OrderBy(u => u.FullName)
            .Select(u => new ManagerOption(u.UserId, u.FullName, u.Email)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerContractView>> GetForCustomerAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var drafts = await db.ContractDrafts.AsNoTracking().Where(d => d.CustomerUserId == customerId)
            .OrderByDescending(d => d.IssuedAt).ThenByDescending(d => d.ContractDraftId)
            .Select(d => new
            {
                d.ContractDraftId, d.Status, d.PaymentOption, d.CoupleName, HallName = d.Hall.Name, d.Slot.SlotName, d.EventDate, d.ContractValue, d.DepositAmount,
                d.Payload, d.CancelReason, d.CancelledAt, ProjectCode = d.Project == null ? null : d.Project.ProjectCode, ManagerName = d.Manager.FullName
            })
            .ToListAsync(cancellationToken);
        var hotline = await EventFlowSupport.LoadHotlineAsync(db, cancellationToken);
        var views = new List<CustomerContractView>(drafts.Count);
        foreach (var d in drafts)
        {
            var deposit = await DepositAsync(d.ContractDraftId, cancellationToken);
            var contract = JsonSerializer.Deserialize<CreateProjectCommand>(d.Payload, Json)!;
            views.Add(new CustomerContractView(d.ContractDraftId, d.Status, d.PaymentOption, d.CoupleName, d.HallName, d.SlotName, d.EventDate, d.ContractValue,
                d.DepositAmount, contract.TableCount, contract.Items ?? [], deposit, await EvidenceAsync(deposit?.Id, cancellationToken), d.CancelReason,
                d.CancelledAt == null ? null : DateTime.SpecifyKind(d.CancelledAt.Value, DateTimeKind.Utc), d.ProjectCode, d.ManagerName, hotline));
        }
        return views;
    }

    public async Task<IReadOnlyList<ManagerPendingContractRow>> GetPendingForManagerAsync(int managerId, CancellationToken cancellationToken = default) =>
        await db.ContractDrafts.AsNoTracking().Where(d => d.ManagerId == managerId && d.Status == ContractDraftStatus.Issued)
            .OrderBy(d => d.EventDate).ThenBy(d => d.ContractDraftId)
            .Select(d => new ManagerPendingContractRow(d.ContractDraftId, d.CoupleName, d.Hall.Name, d.Slot.SlotName, d.EventDate, d.ContractValue, d.PaymentOption,
                d.HoldUntil == null ? null : DateTime.SpecifyKind(d.HoldUntil.Value, DateTimeKind.Utc),
                db.PaymentRequests.Where(r => r.ContractDraftId == d.ContractDraftId).OrderByDescending(r => r.PaymentRequestId).Select(r => r.Code).FirstOrDefault()))
            .ToListAsync(cancellationToken);
}
