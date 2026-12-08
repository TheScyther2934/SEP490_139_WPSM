using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

/// <summary>Reads of the payment issues ("Vấn đề thanh toán"): the Accountant's list and detail (transfer, request, files, log, transfers to merge).</summary>
public sealed class PaymentIssueReads(WpsmDbContext db) : IPaymentIssueReads
{
    private sealed record RowData(PaymentIssue Issue, string? Code, string? ProjectCode, string? OpenedBy, string? AssignedTo);

    private IQueryable<RowData> Rows(IQueryable<PaymentIssue> issues) =>
        issues.Select(i => new RowData(i,
            i.PaymentRequest != null ? i.PaymentRequest.Code : null,
            db.WeddingProjects.Where(p => p.ProjectId == i.ProjectId).Select(p => p.ProjectCode).FirstOrDefault(),
            db.Users.Where(u => u.UserId == i.OpenedBy).Select(u => u.FullName).FirstOrDefault(),
            db.Users.Where(u => u.UserId == i.AssignedTo).Select(u => u.FullName).FirstOrDefault()));

    private static PaymentIssueRow Row(RowData d) =>
        new(d.Issue.PaymentIssueId, d.Issue.Kind, PaymentIssuePolicy.Label(d.Issue.Kind), d.Issue.Severity, d.Issue.Status, d.Issue.Title, d.Issue.Amount, d.Code,
            d.ProjectCode, d.Issue.OpenedAt, d.OpenedBy, d.AssignedTo, d.Issue.ResolvedAt, d.Issue.BankTransactionId != null);

    public async Task<IReadOnlyList<PaymentIssueRow>> ListAsync(string? status, string? severity, string? search, CancellationToken cancellationToken = default)
    {
        // Filter on the entity before projecting (L-21).
        var query = db.PaymentIssues.AsNoTracking();
        query = (status ?? "Open").Trim() switch
        {
            "All" => query,
            PaymentIssueStatus.Resolved => query.Where(i => i.Status == PaymentIssueStatus.Resolved),
            _ => query.Where(i => i.Status != PaymentIssueStatus.Resolved)
        };
        if (severity is PaymentIssueSeverity.Critical or PaymentIssueSeverity.Normal) query = query.Where(i => i.Severity == severity);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = $"%{search.Trim()}%";
            query = query.Where(i => EF.Functions.ILike(i.Title, term) || EF.Functions.ILike(i.Detail, term)
                || (i.PaymentRequest != null && EF.Functions.ILike(i.PaymentRequest.Code, term))
                || (i.BankTransaction != null && i.BankTransaction.Content != null && EF.Functions.ILike(i.BankTransaction.Content, term))
                || db.WeddingProjects.Any(p => p.ProjectId == i.ProjectId && EF.Functions.ILike(p.ProjectCode, term)));
        }
        query = query.OrderBy(i => i.Status == PaymentIssueStatus.Resolved ? 1 : 0).ThenBy(i => i.Severity == PaymentIssueSeverity.Critical ? 0 : 1)
            .ThenBy(i => i.Status == PaymentIssueStatus.Resolved ? DateTime.MinValue : i.OpenedAt).ThenByDescending(i => i.ResolvedAt).Take(300);
        return (await Rows(query).ToListAsync(cancellationToken)).Select(Row).ToList();
    }

    public async Task<PaymentIssueDetail?> GetAsync(int id, CancellationToken cancellationToken = default)
    {
        var data = await Rows(db.PaymentIssues.AsNoTracking().Include(i => i.BankTransaction).Include(i => i.PaymentRequest).ThenInclude(r => r!.ContractDraft)
            .Where(i => i.PaymentIssueId == id)).FirstOrDefaultAsync(cancellationToken);
        if (data is null) return null;
        var issue = data.Issue;
        var tx = issue.BankTransaction;
        var r = issue.PaymentRequest;
        var resolvedBy = issue.ResolvedBy is { } by ? await db.Users.AsNoTracking().Where(u => u.UserId == by).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) : null;

        PaymentIssueRequest? request = null;
        if (r is not null)
        {
            var customer = r.ContractDraft?.CoupleName ?? await db.WeddingProjects.AsNoTracking().Where(p => p.ProjectId == r.ProjectId)
                .Select(p => p.Customer.FullName).FirstOrDefaultAsync(cancellationToken);
            var projectCode = r.ProjectId is { } pid ? await db.WeddingProjects.AsNoTracking().Where(p => p.ProjectId == pid).Select(p => p.ProjectCode).FirstOrDefaultAsync(cancellationToken) : null;
            request = new PaymentIssueRequest(r.PaymentRequestId, r.Code, r.Kind, r.Status, r.Amount, r.ReceivedAmount, r.OverpaidAmount, r.RefundStatus, customer, projectCode);
        }

        var open = issue.Status != PaymentIssueStatus.Resolved;
        var excess = open && issue.Kind == PaymentIssueKinds.Overpaid && r is { RefundStatus: RefundStatus.Pending };
        var refundOwed = !open ? 0m : excess ? r!.OverpaidAmount : tx is { MatchStatus: BankMatchStatus.Unmatched } ? tx.Amount : 0m;
        var canAssign = open && tx is { MatchStatus: BankMatchStatus.Unmatched, TransferType: "in" };

        var evidence = await db.PaymentEvidences.AsNoTracking().Where(e => e.PaymentIssueId == id).OrderBy(e => e.UploadedAt)
            .Select(e => new PaymentIssueEvidenceItem(e.PaymentEvidenceId, e.Kind, e.FileId, e.File.OriginalName, e.UploaderName, e.UploadedAt, e.Note))
            .ToListAsync(cancellationToken);
        var txId = tx?.BankTransactionId;
        var logs = await db.PaymentLogs.AsNoTracking()
            .Where(l => l.PaymentIssueId == id || (txId != null && l.BankTransactionId == txId))
            .OrderBy(l => l.OccurredAt).ThenBy(l => l.PaymentLogId)
            .Select(l => new PaymentIssueLogLine(l.OccurredAt, l.Action, l.Message, l.ActorName, l.ActorRole)).ToListAsync(cancellationToken);
        var candidates = !canAssign ? [] : await db.PaymentIssues.AsNoTracking()
            .Where(i => i.PaymentIssueId != id && i.Status != PaymentIssueStatus.Resolved && i.BankTransaction != null
                && i.BankTransaction.MatchStatus == BankMatchStatus.Unmatched && i.BankTransaction.TransferType == "in")
            .OrderByDescending(i => i.BankTransaction!.TransactionDate).Take(30)
            .Select(i => new PaymentIssueMergeCandidate(i.PaymentIssueId, i.Title, i.BankTransaction!.Amount, i.BankTransaction.TransactionDate, i.BankTransaction.Content))
            .ToListAsync(cancellationToken);

        return new PaymentIssueDetail(Row(data), issue.Detail, issue.Resolution, resolvedBy,
            tx is null ? null : new PaymentIssueTransfer(tx.BankTransactionId, tx.TransactionDate, tx.Amount, tx.TransferType, tx.Content, tx.ReferenceCode, tx.AccountNumber,
                tx.MatchStatus, tx.MatchNote),
            request, refundOwed, canAssign, evidence, logs, candidates);
    }

    public async Task<(int Open, int Critical)> CountOpenAsync(CancellationToken cancellationToken = default)
    {
        var open = db.PaymentIssues.AsNoTracking().Where(i => i.Status != PaymentIssueStatus.Resolved);
        return (await open.CountAsync(cancellationToken), await open.CountAsync(i => i.Severity == PaymentIssueSeverity.Critical, cancellationToken));
    }
}
