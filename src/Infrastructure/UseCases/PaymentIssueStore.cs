using Application.Persistence;
using Application.UseCases;
using Application.UseCases.Payments;
using Domain.Entities;
using Domain.Enums;
using Domain.Rules;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

/// <summary>Payment issue data: the issue with its transfer and request, evidence files (under the event when there is one).</summary>
public sealed class PaymentIssueStore(WpsmDbContext db, IFileService files) : IPaymentIssueStore
{
    private IQueryable<PaymentIssue> Issues() =>
        db.PaymentIssues.Include(i => i.BankTransaction).Include(i => i.PaymentRequest).ThenInclude(r => r!.ContractDraft);

    public Task<PaymentIssue?> GetAsync(int issueId, CancellationToken cancellationToken = default) =>
        Issues().FirstOrDefaultAsync(i => i.PaymentIssueId == issueId, cancellationToken);

    public Task<PaymentIssue?> GetOpenByTransactionAsync(int transactionId, CancellationToken cancellationToken = default) =>
        Issues().FirstOrDefaultAsync(i => i.BankTransactionId == transactionId && i.Status != PaymentIssueStatus.Resolved, cancellationToken);

    public Task<PaymentRequest?> GetRequestByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        db.PaymentRequests.Include(r => r.ContractDraft).FirstOrDefaultAsync(r => r.Code == code, cancellationToken);

    public async Task<IReadOnlyList<PaymentIssue>> GetUnresolvedCriticalAsync(CancellationToken cancellationToken = default) =>
        await db.PaymentIssues.Where(i => i.Severity == PaymentIssueSeverity.Critical && i.Status != PaymentIssueStatus.Resolved)
            .OrderBy(i => i.OpenedAt).ToListAsync(cancellationToken);

    public async Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) ?? "";

    public Task<StoredFileView> StoreEvidenceAsync(PaymentIssue issue, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default) =>
        issue.ProjectId is { } projectId
            ? files.StoreAsync(projectId, "PaymentEvidence", file.FileName, file.Content, uploadedBy, cancellationToken)
            : files.StoreForPaymentIssueAsync(issue.PaymentIssueId, "PaymentEvidence", file.FileName, file.Content, uploadedBy, cancellationToken);

    public void Add(PaymentIssue issue) => db.PaymentIssues.Add(issue);
    public void Add(PaymentEvidence evidence) => db.PaymentEvidences.Add(evidence);
}

/// <summary>Wording and recipients of the payment issue reminders (staged, saved by the use case).</summary>
public sealed class PaymentIssueMessages(WpsmDbContext db) : IPaymentIssueMessages
{
    public async Task CriticalIssueReminderAsync(PaymentIssue issue, CancellationToken cancellationToken = default)
    {
        var hours = (int)(DateTime.UtcNow - issue.OpenedAt).TotalHours;
        var message = $"Vấn đề thanh toán nghiêm trọng #{issue.PaymentIssueId} chưa xử lý sau {hours} giờ: {issue.Title}";
        foreach (var id in await db.Users.AsNoTracking().Where(u => u.Role == AccountPolicy.Accountant && u.Status == "Active").Select(u => u.UserId).ToListAsync(cancellationToken))
            OperationsSupport.Notify(db, id, NotificationTypes.Payment, message, $"/accountant/payment-issues/{issue.PaymentIssueId}");
    }
}
