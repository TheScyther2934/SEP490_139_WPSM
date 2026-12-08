using Application.Persistence;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Payments;

/// <summary>Data access of the payment issues; implemented in Infrastructure. Entities come back tracked.</summary>
public interface IPaymentIssueStore
{
    /// <summary>The issue with its bank transaction and its request (with the request's draft); null when none.</summary>
    Task<PaymentIssue?> GetAsync(int issueId, CancellationToken cancellationToken = default);
    /// <summary>The open issue about this bank transaction, if any.</summary>
    Task<PaymentIssue?> GetOpenByTransactionAsync(int transactionId, CancellationToken cancellationToken = default);
    /// <summary>The request with this transfer code (with its draft); null when none.</summary>
    Task<PaymentRequest?> GetRequestByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PaymentIssue>> GetUnresolvedCriticalAsync(CancellationToken cancellationToken = default);
    Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default);
    /// <summary>Stores an evidence file under the issue (or its event when it has one). Saves its own row: call inside the transaction.</summary>
    Task<StoredFileView> StoreEvidenceAsync(PaymentIssue issue, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default);
    void Add(PaymentIssue issue);
    void Add(PaymentEvidence evidence);
}

public interface IPaymentIssueMessages
{
    /// <summary>Every active Accountant: a critical issue is still open after 24 hours.</summary>
    Task CriticalIssueReminderAsync(PaymentIssue issue, CancellationToken cancellationToken = default);
}

public sealed record OpenPaymentIssueCommand(string? Kind, string? Severity, string? Title, string? Detail, string? PaymentCode, decimal? Amount, UploadedFile? Evidence);
public sealed record AssignTransferCommand(string? PaymentCode, IReadOnlyList<int>? MergeIssueIds, string? Note);
public sealed record RefundCommand(decimal Amount, string? Note, UploadedFile? Proof);

/// <summary>Shared steps: evidence, closing with a log line.</summary>
internal static class IssueSteps
{
    public static async Task AddEvidenceAsync(IPaymentIssueStore store, PaymentIssue issue, UploadedFile file, string kind, string? note, int userId, string userName,
        DateTime now, CancellationToken cancellationToken, int? requestId = null)
    {
        var stored = await store.StoreEvidenceAsync(issue, file, userId, cancellationToken);
        store.Add(new PaymentEvidence { Kind = kind, PaymentIssueId = issue.PaymentIssueId, PaymentRequestId = requestId, FileId = stored.Id, UploadedBy = userId,
            UploaderName = userName, UploadedAt = now, Note = note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 500)] : null });
    }

    public static void Close(IPaymentLog log, PaymentIssue issue, string resolution, int userId, string userName, DateTime now, string? code = null)
    {
        issue.Resolve(resolution, userId, now);
        log.Write(new PaymentLogEntry(PaymentLogActions.IssueResolved, $"{userName} đóng vấn đề #{issue.PaymentIssueId} ({issue.Title}): {resolution}",
            issue.PaymentRequestId, code, issue.BankTransactionId, issue.PaymentIssueId, issue.ProjectId));
    }
}

/// <summary>Use case (Accountant): open an issue by hand (customer says they paid, a reversal, a wrong amount…), optionally with a file. Logged.</summary>
public sealed class OpenPaymentIssue(IPaymentIssueStore store, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<int> HandleAsync(OpenPaymentIssueCommand command, int accountantId, CancellationToken cancellationToken = default)
    {
        var (kind, severity, title, detail) = PaymentIssuePolicy.EnsureManual(command.Kind, command.Severity, command.Title, command.Detail);
        PaymentRequest? request = null;
        if (!string.IsNullOrWhiteSpace(command.PaymentCode))
            request = await store.GetRequestByCodeAsync(command.PaymentCode.Trim().ToUpperInvariant(), cancellationToken)
                ?? throw new BusinessRuleException("Không có phiếu nào với mã này.");
        if (command.Amount is < 0) throw new BusinessRuleException("Số tiền không hợp lệ.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var issue = PaymentIssue.Open(kind, severity, title, detail, accountantId, now, request?.PaymentRequestId, null, request?.ProjectId, command.Amount);
        issue.AssignedTo = accountantId;
        store.Add(issue);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        if (command.Evidence is { Content.Length: > 0 } file)
            await IssueSteps.AddEvidenceAsync(store, issue, file, PaymentEvidenceKinds.IssueEvidence, null, accountantId, by, now, cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.IssueOpened, $"{by} mở vấn đề thanh toán: {title}", request?.PaymentRequestId, request?.Code, null,
            issue.PaymentIssueId, request?.ProjectId, new { kind, severity, detail }));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(request?.ContractDraftId, request?.Code, "Issue", title), cancellationToken);
        return issue.PaymentIssueId;
    }
}

/// <summary>Use case (Accountant): take an issue (shown as being handled, so two people do not handle it twice).</summary>
public sealed class TakePaymentIssue(IPaymentIssueStore store, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int issueId, int accountantId, CancellationToken cancellationToken = default)
    {
        var issue = await store.GetAsync(issueId, cancellationToken);
        if (issue is null) return false;
        issue.Take(accountantId);
        log.Write(new PaymentLogEntry(PaymentLogActions.IssueUpdated, $"{await store.GetUserNameAsync(accountantId, cancellationToken)} nhận xử lý vấn đề #{issueId}",
            issue.PaymentRequestId, issue.PaymentRequest?.Code, issue.BankTransactionId, issueId, issue.ProjectId));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (Accountant): add a file to an issue (bank statement, customer's screenshot…). Logged.</summary>
public sealed class AddPaymentIssueEvidence(IPaymentIssueStore store, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int issueId, UploadedFile file, string? note, int accountantId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var issue = await store.GetAsync(issueId, cancellationToken);
        if (issue is null) return false;
        PaymentIssuePolicy.EnsureOpen(issue.Status);
        if (file.Content.Length == 0) throw new BusinessRuleException("Chọn tệp chứng từ.");
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        await IssueSteps.AddEvidenceAsync(store, issue, file, PaymentEvidenceKinds.IssueEvidence, note, accountantId, by, DateTime.UtcNow, cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.EvidenceAdded, $"{by} thêm chứng từ cho vấn đề #{issueId}: {file.FileName}", issue.PaymentRequestId,
            issue.PaymentRequest?.Code, issue.BankTransactionId, issueId, issue.ProjectId));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (Accountant): close an issue without moving money (explained to the customer, duplicate report…), with a written resolution.</summary>
public sealed class ResolvePaymentIssue(IPaymentIssueStore store, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int issueId, string? resolution, int accountantId, CancellationToken cancellationToken = default)
    {
        var issue = await store.GetAsync(issueId, cancellationToken);
        if (issue is null) return false;
        var text = PaymentIssuePolicy.EnsureResolution(resolution);
        IssueSteps.Close(log, issue, text, accountantId, await store.GetUserNameAsync(accountantId, cancellationToken), DateTime.UtcNow, issue.PaymentRequest?.Code);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
}

/// <summary>
/// Use case (Accountant): the money of an issue belongs to a request (customer typed the code wrong, or paid in two transfers). The transfer of
/// this issue, plus the transfers of the issues merged with it, are assigned to the request when together they reach its amount; the request is
/// paid by bank (an excess opens an Overpaid issue for the refund) and every merged issue is closed. The caller then creates the event or
/// completes the settlement, as for an automatic match.
/// </summary>
public sealed class AssignTransferToRequest(IPaymentIssueStore store, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<MatchResult?> HandleAsync(int issueId, AssignTransferCommand command, int accountantId, CancellationToken cancellationToken = default)
    {
        var issue = await store.GetAsync(issueId, cancellationToken);
        if (issue is null) return null;
        PaymentIssuePolicy.EnsureOpen(issue.Status);
        var code = (command.PaymentCode ?? issue.PaymentRequest?.Code ?? "").Trim().ToUpperInvariant();
        var request = code.Length > 0 ? await store.GetRequestByCodeAsync(code, cancellationToken) : null;
        if (request is null) throw new BusinessRuleException("Nhập mã phiếu đúng để gán tiền.");

        var issues = new List<PaymentIssue> { issue };
        foreach (var otherId in (command.MergeIssueIds ?? []).Distinct().Where(id => id != issueId))
        {
            var other = await store.GetAsync(otherId, cancellationToken) ?? throw new BusinessRuleException($"Không có vấn đề #{otherId}.");
            PaymentIssuePolicy.EnsureOpen(other.Status);
            issues.Add(other);
        }
        var transfers = issues.Where(i => i.BankTransaction is not null).Select(i => i.BankTransaction!).DistinctBy(t => t.BankTransactionId).ToList();
        PaymentIssuePolicy.EnsureCanAssign(transfers.Select(t => (t.MatchStatus, t.TransferType, t.Amount)).ToList(), request.Status, request.Amount);

        var now = DateTime.UtcNow;
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        var received = transfers.Sum(t => t.Amount);
        request.PayByAssignedTransfers(received, transfers.Max(t => t.TransactionDate), accountantId);
        var note = command.Note?.Trim() is { Length: > 0 } n ? n : null;
        foreach (var t in transfers)
        {
            t.MatchStatus = BankMatchStatus.Matched;
            t.PaymentRequestId = request.PaymentRequestId;
            t.MatchedAt = now;
            t.MatchedBy = accountantId;
            t.MatchNote = transfers.Count > 1 ? $"Gộp tay {transfers.Count} giao dịch vào {request.Code}" : $"Gán tay vào {request.Code}";
        }
        var amount = EventStageRules.Vnd(received);
        log.Write(new PaymentLogEntry(PaymentLogActions.TransactionMatched,
            $"{by} gán {amount} ({transfers.Count} giao dịch) vào phiếu {request.Code}{(note is null ? "" : $": {note}")}", request.PaymentRequestId, request.Code,
            transfers[0].BankTransactionId, issue.PaymentIssueId, request.ProjectId, new { transactions = transfers.Select(t => t.BankTransactionId), received, note }));
        log.Write(new PaymentLogEntry(PaymentLogActions.Paid, $"Phiếu {request.Code} đã thanh toán qua chuyển khoản (kế toán gán tay)", request.PaymentRequestId,
            request.Code, transfers[0].BankTransactionId, issue.PaymentIssueId, request.ProjectId));
        if (request.OverpaidAmount > 0)
        {
            var extra = EventStageRules.Vnd(request.OverpaidAmount);
            var overpaid = PaymentIssue.Open(PaymentIssueKinds.Overpaid, PaymentIssueSeverity.Normal, $"Khách chuyển thừa {extra} cho phiếu {request.Code}",
                $"Nhận {amount}, phiếu {EventStageRules.Vnd(request.Amount)}. Phải hoàn {extra} cho khách.", null, now, request.PaymentRequestId,
                transfers[^1].BankTransactionId, request.ProjectId, request.OverpaidAmount);
            store.Add(overpaid);
            log.Write(new PaymentLogEntry(PaymentLogActions.OverpaidFlagged, $"Thừa {extra} cho phiếu {request.Code}, chờ hoàn tiền", request.PaymentRequestId, request.Code,
                ProjectId: request.ProjectId));
        }
        foreach (var i in issues)
        {
            i.PaymentRequestId ??= request.PaymentRequestId;
            i.ProjectId ??= request.ProjectId;
            IssueSteps.Close(log, i, $"Gán tiền vào phiếu {request.Code}{(issues.Count > 1 ? $" (gộp {issues.Count} vấn đề)" : "")}{(note is null ? "" : $": {note}")}",
                accountantId, by, now, request.Code);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(request.ContractDraftId, request.Code, request.Status, $"Đã gán {amount} vào phiếu {request.Code}",
            request.ContractDraft?.CustomerUserId, request.ContractDraft?.ManagerId), cancellationToken);
        return request.Kind == PaymentKinds.Settlement ? new MatchResult(null, request.PaymentRequestId) : new MatchResult(request.ContractDraftId, null);
    }
}

/// <summary>
/// Use case (Accountant): the money owed back was refunded by hand (SePay does not report money out yet), with the proof. For an overpaid
/// request the excess; for money that belongs to no request (unmatched, double, after cancel) the whole transfer. The issue is closed. Logged.
/// </summary>
public sealed class RecordPaymentRefund(IPaymentIssueStore store, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int issueId, RefundCommand command, int accountantId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var issue = await store.GetAsync(issueId, cancellationToken);
        if (issue is null) return false;
        PaymentIssuePolicy.EnsureOpen(issue.Status);
        var request = issue.PaymentRequest;
        var excess = request is { RefundStatus: RefundStatus.Pending } && issue.Kind == PaymentIssueKinds.Overpaid;
        var tx = issue.BankTransaction;
        var owed = excess ? request!.OverpaidAmount : tx is { MatchStatus: BankMatchStatus.Unmatched } ? tx.Amount : 0m;
        PaymentIssuePolicy.EnsureRefund(command.Amount, owed, command.Proof is { Content.Length: > 0 });

        var now = DateTime.UtcNow;
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        await IssueSteps.AddEvidenceAsync(store, issue, command.Proof!, PaymentEvidenceKinds.RefundProof, command.Note, accountantId, by, now, cancellationToken,
            excess ? request!.PaymentRequestId : null);
        if (excess) request!.MarkRefunded(accountantId, now);
        else
        {
            tx!.MatchStatus = BankMatchStatus.Ignored;
            tx.MatchedAt = now;
            tx.MatchedBy = accountantId;
            tx.MatchNote = "Đã hoàn tiền cho khách";
        }
        var amount = EventStageRules.Vnd(command.Amount);
        log.Write(new PaymentLogEntry(PaymentLogActions.Refunded, $"{by} hoàn {amount} cho khách ({issue.Title}){(command.Note is { Length: > 0 } n ? $": {n}" : "")}",
            request?.PaymentRequestId, request?.Code, tx?.BankTransactionId, issue.PaymentIssueId, issue.ProjectId, new { amount = command.Amount, note = command.Note }));
        IssueSteps.Close(log, issue, $"Đã hoàn {amount} cho khách, có chứng từ{(command.Note is { Length: > 0 } m ? $": {m}" : ".")}", accountantId, by, now, request?.Code);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}

/// <summary>Use case (hourly job): critical issues still open after 24 hours are reminded to every Accountant, at most once a day each.</summary>
public sealed class RemindCriticalPaymentIssues(IPaymentIssueStore store, IPaymentIssueMessages messages, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<int> HandleAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var count = 0;
        foreach (var issue in await store.GetUnresolvedCriticalAsync(cancellationToken))
        {
            if (!PaymentIssuePolicy.NeedsReminder(issue.Severity, issue.Status, issue.OpenedAt, issue.LastRemindedAt, now)) continue;
            issue.LastRemindedAt = now;
            await messages.CriticalIssueReminderAsync(issue, cancellationToken);
            log.Write(new PaymentLogEntry(PaymentLogActions.IssueUpdated, $"Nhắc kế toán: vấn đề nghiêm trọng #{issue.PaymentIssueId} chưa xử lý sau 24 giờ ({issue.Title})",
                issue.PaymentRequestId, null, issue.BankTransactionId, issue.PaymentIssueId, issue.ProjectId));
            count++;
        }
        if (count > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        return count;
    }
}
