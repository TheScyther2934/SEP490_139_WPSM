using System.Security.Cryptography;
using Application.Persistence;
using Application.UseCases.Payments;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.Settlement;

/// <summary>Data access of the settlement request (phiếu tất toán MSKTT); implemented in Infrastructure. Entities come back tracked.</summary>
public interface ISettlementRequestStore
{
    /// <summary>The event with its customer, Manager, hall, slot and payments (no scope: the use case checks who may act).</summary>
    Task<WeddingProject?> GetEventAsync(string projectCode, CancellationToken cancellationToken = default);
    /// <summary>A settlement request of the event that is waiting (draft or sent) or paid; a returned (cancelled) one does not count.</summary>
    Task<bool> HasActiveRequestAsync(int projectId, CancellationToken cancellationToken = default);
    /// <summary>The settlement request with its event (customer, Manager, hall, slot, payments); null when none or not a settlement.</summary>
    Task<PaymentRequest?> GetRequestAsync(int requestId, CancellationToken cancellationToken = default);
    Task<long> NextPaymentSerialAsync(CancellationToken cancellationToken = default);
    Task<string> GetPaymentCodePrefixAsync(CancellationToken cancellationToken = default);
    Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default);
    /// <summary>Stores a cash receipt photo of the event (checked by content). Saves its own row: call inside the transaction.</summary>
    Task<StoredFileView> StoreEvidenceAsync(int projectId, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default);
    void Add(PaymentRequest request);
    void Add(PaymentEvidence evidence);
}

/// <summary>What the settlement messages need, copied from the request and its event.</summary>
public sealed record SettlementNotice(int RequestId, string Code, int ProjectId, string ProjectCode, int ManagerId, int CustomerId, string CustomerName,
    string CustomerEmail, decimal Amount, DateOnly? DueDate, string? BankName, string? AccountNumber, string? AccountHolder, string? QrUrl)
{
    public static SettlementNotice Of(PaymentRequest request, WeddingProject project) =>
        new(request.PaymentRequestId, request.Code, project.ProjectId, project.ProjectCode, project.ManagerId, project.CustomerId, project.Customer.FullName,
            project.Customer.Email, request.Amount, request.DueDate, request.BankName, request.AccountNumber, request.AccountHolder,
            request.AccountNumber is null ? null : PaymentQrPolicy.SepayImageUrl(request.BankBin, request.AccountNumber, request.Amount, request.Code));
}

/// <summary>Notifications and emails of the settlement request (staged in the DbContext, saved by the use case).</summary>
public interface ISettlementMessages
{
    /// <summary>Every active Accountant: an event is operated, a settlement draft waits for approval.</summary>
    Task OperationsReportedAsync(SettlementNotice notice, string managerName, CancellationToken cancellationToken = default);
    /// <summary>The Manager: the Accountant returned the draft, with the reason.</summary>
    Task SettlementReturnedAsync(SettlementNotice notice, string reason, CancellationToken cancellationToken = default);
    /// <summary>The customer (notification + email with the SePay QR) and the Manager: the request was sent.</summary>
    Task SettlementSentAsync(SettlementNotice notice, CancellationToken cancellationToken = default);
    /// <summary>The Manager and every active Accountant: the settlement is paid, the event settled.</summary>
    Task SettlementPaidAsync(SettlementNotice notice, string method, CancellationToken cancellationToken = default);
}

/// <summary>
/// Use case (Manager in charge): the event was operated and everything is final. The event becomes held (stage 5) and the settlement request is
/// drafted for the remainder (contract after adjustments + confirmed addon contracts - what was paid). The Accountants are told. Co-operators
/// only watch, so they cannot report. Replaces the daily job that issued invoices by date.
/// </summary>
public sealed class ReportOperationsDone(ISettlementRequestStore store, ISettlementStore settlement, ISettlementMessages messages, IPaymentLog log,
    IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<string?> HandleAsync(string projectCode, int managerId, string? note, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var project = await store.GetEventAsync(projectCode, cancellationToken);
        if (project is null) return null;
        // The settlement request freezes addons; a pending request would be impossible to confirm afterwards, so it must be resolved first.
        var pendingAddons = project.AddonContracts.Count(a => a.Status == AddonContractPolicy.PendingCustomer);
        if (pendingAddons > 0)
            throw new BusinessRuleException($"Còn {pendingAddons} phát sinh chưa được khách xác nhận. Hãy xử lý trước khi báo đã điều hành xong.");
        SettlementRequestPolicy.EnsureCanReportDone(project.ManagerId == managerId, project.Status, project.EventDate, VietnamTime.GetVietnamToday(),
            await store.HasActiveRequestAsync(project.ProjectId, cancellationToken));
        var outstanding = SettlementPolicy.Outstanding(project.CurrentTotal, await settlement.GetConfirmedAddonTotalAsync(project.ProjectId, cancellationToken),
            project.Payments.Select(p => (p.Status, p.Amount)));
        SettlementRequestPolicy.EnsureSomethingDue(outstanding);

        var now = DateTime.UtcNow;
        var code = PaymentCodePolicy.Create(await store.GetPaymentCodePrefixAsync(cancellationToken), PaymentKinds.Settlement,
            await store.NextPaymentSerialAsync(cancellationToken), PaymentCodePolicy.NewCheck(RandomNumberGenerator.GetInt32));
        var text = note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 1000)] : null;
        project.MarkHeld();
        var request = PaymentRequest.NewSettlementDraft(code, project.ProjectId, outstanding, text, managerId, now);
        store.Add(request);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var managerName = await store.GetUserNameAsync(managerId, cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.ApprovalRequested,
            $"{managerName} báo đã điều hành xong sự kiện {project.ProjectCode}; lập phiếu tất toán {code} {EventStageRules.Vnd(outstanding)}, chờ kế toán duyệt",
            request.PaymentRequestId, code, ProjectId: project.ProjectId, Detail: new { amount = outstanding, note = text }));
        await messages.OperationsReportedAsync(SettlementNotice.Of(request, project), managerName, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(null, code, request.Status, $"Sự kiện {project.ProjectCode} chờ duyệt tất toán"), cancellationToken);
        return code;
    }
}

/// <summary>
/// Use case (Accountant): approve the settlement draft. The amount is computed again (nothing can change after the report, but the money is
/// checked at the moment it is sent), the receiving account is frozen on the request, the settlement invoice and its due payment are staged
/// (customer screens and reports read them), then the customer gets the request with the SePay QR. Logged.
/// </summary>
public sealed class ApproveSettlementRequest(ISettlementRequestStore store, ISettlementStore settlement, IPaymentAccountStore accounts, ISettlementMessages messages,
    IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<string?> HandleAsync(int requestId, int accountantId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var request = await store.GetRequestAsync(requestId, cancellationToken);
        if (request?.Project is not { } project) return null;
        var account = await accounts.GetActiveAsync(cancellationToken);
        SettlementRequestPolicy.EnsureCanApprove(request.Status, account is not null);
        var outstanding = SettlementPolicy.Outstanding(project.CurrentTotal, await settlement.GetConfirmedAddonTotalAsync(project.ProjectId, cancellationToken),
            project.Payments.Select(p => (p.Status, p.Amount)));
        SettlementRequestPolicy.EnsureSomethingDue(outstanding);

        var now = DateTime.UtcNow;
        var invoice = await settlement.StageInvoiceAsync(project, accountantId, cancellationToken);
        var previous = request.Amount;
        request.ApproveSettlement(outstanding, account!, invoice.DueDate, accountantId, now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.Approved,
            $"{by} duyệt phiếu tất toán {request.Code} {EventStageRules.Vnd(outstanding)} của sự kiện {project.ProjectCode}, hạn {invoice.DueDate:dd/MM/yyyy}"
                + (previous != outstanding ? $" (lúc báo xong: {EventStageRules.Vnd(previous)})" : ""),
            request.PaymentRequestId, request.Code, ProjectId: project.ProjectId,
            Detail: new { amount = outstanding, previous, dueDate = invoice.DueDate, invoice = invoice.InvoiceCode, account = PaymentAccountPolicy.Masked(account!.BankName, account.AccountNumber) }));
        log.Write(new PaymentLogEntry(PaymentLogActions.RequestIssued, $"Gửi phiếu tất toán {request.Code} cho khách {project.Customer.FullName} (có mã QR SePay)",
            request.PaymentRequestId, request.Code, ProjectId: project.ProjectId));
        var notice = SettlementNotice.Of(request, project);
        await messages.SettlementSentAsync(notice, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(null, request.Code, request.Status, $"Đã gửi phiếu tất toán {request.Code} cho khách",
            project.CustomerId, project.ManagerId), cancellationToken);
        return request.Code;
    }
}

/// <summary>Use case (Accountant): return the settlement draft to the Manager with a reason; the Manager reports again once fixed. Logged.</summary>
public sealed class ReturnSettlementRequest(ISettlementRequestStore store, ISettlementMessages messages, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int requestId, string? reason, int accountantId, CancellationToken cancellationToken = default)
    {
        var request = await store.GetRequestAsync(requestId, cancellationToken);
        if (request?.Project is not { } project) return false;
        var text = SettlementRequestPolicy.EnsureReturnReason(request.Status, reason);
        request.ReturnSettlement(text, accountantId, DateTime.UtcNow);
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.Rejected, $"{by} trả lại phiếu tất toán {request.Code} của sự kiện {project.ProjectCode}: {text}",
            request.PaymentRequestId, request.Code, ProjectId: project.ProjectId, Detail: new { reason = text }));
        await messages.SettlementReturnedAsync(SettlementNotice.Of(request, project), text, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(null, request.Code, request.Status, $"Phiếu tất toán {request.Code} bị trả lại", ManagerId: project.ManagerId), cancellationToken);
        return true;
    }
}

public sealed record CollectSettlementCashCommand(decimal Amount, string? Note, UploadedFile? Receipt);

/// <summary>
/// Use case (Accountant only): the customer paid the settlement in cash, the exact amount at once (part transfer + part cash counts as cash,
/// the Accountant answers for it). The request is paid and the settlement completed (<see cref="SettlementCompletion"/>). Logged.
/// </summary>
public sealed class CollectSettlementCash(ISettlementRequestStore store, ISettlementStore settlement, ISettlementDocuments documents, IEventMessages events,
    ISettlementMessages messages, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<bool> HandleAsync(int requestId, CollectSettlementCashCommand command, int accountantId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var request = await store.GetRequestAsync(requestId, cancellationToken);
        if (request?.Project is not { } project) return false;
        SettlementRequestPolicy.EnsureCanCollectCash(request.Status, request.Amount, command.Amount);
        var now = DateTime.UtcNow;
        request.ConfirmCash(accountantId, now);
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        if (command.Receipt is { Content.Length: > 0 } file)
        {
            var stored = await store.StoreEvidenceAsync(project.ProjectId, file, accountantId, cancellationToken);
            store.Add(new PaymentEvidence { Kind = PaymentEvidenceKinds.CashReceipt, PaymentRequestId = request.PaymentRequestId, FileId = stored.Id, UploadedBy = accountantId,
                UploaderName = by, UploadedAt = now, Note = command.Note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 500)] : null });
        }
        log.Write(new PaymentLogEntry(PaymentLogActions.CashCollected, $"{by} thu tiền mặt {EventStageRules.Vnd(request.Amount)} cho phiếu tất toán {request.Code}",
            request.PaymentRequestId, request.Code, ProjectId: project.ProjectId, Detail: new { note = command.Note }));
        await new SettlementCompletion(settlement, documents, events, messages, log, unitOfWork).CompleteAsync(request, project, accountantId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(null, request.Code, request.Status, $"Đã thu tất toán {EventStageRules.Vnd(request.Amount)}, sự kiện {project.ProjectCode} đã tất toán",
            project.CustomerId, project.ManagerId), cancellationToken);
        return true;
    }
}

/// <summary>
/// Use case (after SePay matched a transfer to a settlement request): the settlement is completed. Own scope, called by the webhook endpoint and
/// the reconciliation, so a failure leaves the matched transaction untouched (the Accountant sees the request paid and the event not settled).
/// </summary>
public sealed class CompletePaidSettlement(ISettlementRequestStore store, ISettlementStore settlement, ISettlementDocuments documents, IEventMessages events,
    ISettlementMessages messages, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(int requestId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var request = await store.GetRequestAsync(requestId, cancellationToken);
        if (request?.Project is not { } project || request.Status != PaymentRequestStatus.Paid || project.Status == EventStatus.Settled) return;
        await new SettlementCompletion(settlement, documents, events, messages, log, unitOfWork)
            .CompleteAsync(request, project, request.ApprovedBy ?? request.IssuedBy ?? request.CreatedBy, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(null, request.Code, request.Status, $"Sự kiện {project.ProjectCode} đã tất toán (SePay xác nhận)",
            project.CustomerId, project.ManagerId), cancellationToken);
    }
}

/// <summary>
/// The paid settlement request closes the event: the settlement payment row is recorded paid with the settlement receipt PDF as its receipt
/// (CK_Payment_Paid wants a file for a transfer, and the PDF is stored before the row becomes paid), the invoice paid, the event settled, everyone told.
/// </summary>
internal sealed class SettlementCompletion(ISettlementStore settlement, ISettlementDocuments documents, IEventMessages events, ISettlementMessages messages,
    IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task CompleteAsync(PaymentRequest request, WeddingProject project, int recordedBy, CancellationToken cancellationToken)
    {
        var invoice = await settlement.StageInvoiceAsync(project, recordedBy, cancellationToken);
        var payment = project.Payments.FirstOrDefault(p => p.PaymentType == PaymentKinds.Settlement);
        if (payment is null)
        {
            payment = Payment.NewSettlement(project.ProjectId, invoice.DueDate);
            settlement.Add(payment);
        }
        var method = request.PaidMethod ?? PaymentMethods.Bank;
        var paidDay = DateOnly.FromDateTime(VietnamTime.ConvertUtcToVietnam(request.PaidAt ?? DateTime.UtcNow));
        var receipt = await documents.StorePaidSettlementReceiptAsync(project, recordedBy, request.Amount, method, paidDay, cancellationToken);
        payment.RecordSettlement(request.Amount, method == PaymentMethods.Cash ? SettlementPolicy.Cash : SettlementPolicy.Bank, paidDay, recordedBy,
            receipt.Key, receipt.Name, receipt.ContentType);
        // A request still waiting for the customer can no longer be confirmed once the event is settled.
        var cancelledAddons = project.CancelPendingAddons(AddonContractPolicy.CancelledOnSettlementReason, DateTime.UtcNow);
        project.MarkHeld();
        project.MarkSettled();
        invoice.MarkPaid(DateTime.UtcNow);
        log.Write(new PaymentLogEntry(PaymentLogActions.Paid,
            $"Phiếu tất toán {request.Code} đã thanh toán ({(method == PaymentMethods.Cash ? "tiền mặt" : "chuyển khoản")}); sự kiện {project.ProjectCode} đã tất toán",
            request.PaymentRequestId, request.Code, ProjectId: project.ProjectId, Detail: new { amount = request.Amount, method, invoice = invoice.InvoiceCode }));
        await events.SettlementRecordedAsync(project.CustomerId, project.ProjectCode, request.Amount, cancellationToken);
        await messages.SettlementPaidAsync(SettlementNotice.Of(request, project), method, cancellationToken);
        var party = new EventParty(project.ProjectId, project.ProjectCode, project.Status, project.EventDate,
            project.CustomerId, project.Customer.FullName, project.Customer.Email);
        foreach (var addon in cancelledAddons)
            await events.AddonCancelledAsync(party, addon.AddonCode, addon.CancelReason!, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
