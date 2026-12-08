using System.Security.Cryptography;
using System.Text.Json;
using Application.Auth;
using Application.Persistence;
using Application.UseCases.EventBooking;
using Application.UseCases.Payments;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;

namespace Application.UseCases.ContractDrafts;

/// <summary>Data access for contract drafts and their deposit requests; implemented in Infrastructure. Entities come back tracked.</summary>
public interface IContractDraftStore
{
    Task<ContractDraft?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Add(ContractDraft draft);
    /// <summary>True when another issued draft holds this hall slot on this date.</summary>
    Task<bool> IsHeldByAnotherAsync(int hallId, int slotId, DateOnly eventDate, int exceptDraftId, CancellationToken cancellationToken = default);
    Task<PaymentRequest?> GetOpenDepositAsync(int draftId, CancellationToken cancellationToken = default);
    /// <summary>A deposit already paid (SePay matched the transfer) whose event is not created yet: only the signed contract is missing.</summary>
    Task<PaymentRequest?> GetPaidUnconvertedDepositAsync(int draftId, CancellationToken cancellationToken = default);
    void Add(PaymentRequest request);
    void Add(PaymentEvidence evidence);
    /// <summary>Next number of the PaymentCodeSerial sequence.</summary>
    Task<long> NextPaymentSerialAsync(CancellationToken cancellationToken = default);
    Task<string> GetPaymentCodePrefixAsync(CancellationToken cancellationToken = default);
    /// <summary>Stores a payment evidence file of the event (type checked by content, phone photos converted).</summary>
    Task<StoredFileView> StoreEvidenceAsync(int projectId, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default);
    /// <summary>Same, before the event exists (signed contract of a transfer from home): kept under the draft.</summary>
    Task<StoredFileView> StoreDraftEvidenceAsync(int draftId, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default);
    /// <summary>The signed contract already stored for this deposit request (with its storage key), or null.</summary>
    Task<StoredFileView?> GetSignedContractAsync(int paymentRequestId, CancellationToken cancellationToken = default);
    /// <summary>The files of this request stored before the event existed now belong to the event.</summary>
    Task AttachDraftFilesAsync(int paymentRequestId, int projectId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ContractDraft>> GetIssuedHeldBeforeAsync(DateTime holdUntilBefore, CancellationToken cancellationToken = default);
    /// <summary>Transfers from home still unpaid, not reminded yet, whose hold ends between now and <paramref name="holdUntilBefore"/>.</summary>
    Task<IReadOnlyList<ContractDraft>> GetTransfersToRemindAsync(DateTime nowUtc, DateTime holdUntilBefore, CancellationToken cancellationToken = default);
    Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default);
}

internal static class DraftJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    public static string Write(CreateProjectCommand command) => JsonSerializer.Serialize(command, Options);
    public static CreateProjectCommand Read(string payload) =>
        JsonSerializer.Deserialize<CreateProjectCommand>(payload, Options) ?? throw new InvalidOperationException("Hợp đồng nháp bị hỏng.");
}

internal static class DraftNotices
{
    public static DepositNotice Of(ContractDraft draft, PaymentRequest request) =>
        new(draft.ContractDraftId, draft.CustomerUserId, draft.CoupleName, draft.CustomerEmail, draft.ManagerId, draft.Hall.Name, draft.Slot.SlotName, draft.EventDate,
            request.Code, request.Amount, request.BankName, request.AccountNumber, request.AccountHolder, draft.HoldUntil ?? request.HoldUntil ?? DateTime.UtcNow,
            PaymentQrPolicy.SepayImageUrl(request.BankBin, request.AccountNumber, request.Amount, request.Code));
}

/// <summary>
/// Transfer from home: the customer account must exist before the event so the customer can see the request and pay. An existing customer
/// is reused (reactivated); a staff email is refused. The new account is attached to the draft (saved with it).
/// </summary>
internal static class DraftCustomerAccount
{
    public static async Task<string?> EnsureAsync(ContractDraft draft, IEventBookingStore booking, IPasswordService passwords, IPaymentLog log, PaymentRequest request,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (draft.CustomerUserId is not null) return null;
        var customer = EventBookingPolicy.ValidateCustomer(draft.CoupleName, draft.CustomerEmail, draft.CustomerPhone);
        var account = await booking.FindUserByEmailAsync(customer.Email, cancellationToken);
        string? temporaryPassword = null;
        if (account is not null) account.PrepareForNewBooking();
        else
        {
            temporaryPassword = passwords.NewTemporaryPassword();
            account = User.NewCustomer(customer, passwords.Hash(temporaryPassword), DateTime.UtcNow);
        }
        draft.Customer = account;
        // Saved with the draft: CK_ContractDrafts_LaterTransfer refuses a transfer from home without its customer account.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        var paymentCode = request.Code;
        log.Write(new PaymentLogEntry(PaymentLogActions.CustomerAccountCreated,
            temporaryPassword is null ? $"Gắn tài khoản khách đã có ({account.Email}) vào phiếu cọc {paymentCode}" : $"Tạo tài khoản khách {account.Email} cho phiếu cọc {paymentCode} (khách về nhà chuyển khoản)",
            request.PaymentRequestId, paymentCode, Detail: new { draftId = draft.ContractDraftId, customerId = account.UserId, newAccount = temporaryPassword is not null }));
        return temporaryPassword;
    }
}

/// <summary>
/// Use case (accountant): save a contract draft, new or still in draft. The form is checked like signing an event (customer, hall, slot,
/// services, price frames, deposit) so a draft can always be issued; a slot already taken by an event is refused early. Holds nothing.
/// </summary>
public sealed class SaveContractDraft(IContractDraftStore store, IEventBookingStore booking, IUnitOfWork unitOfWork)
{
    public async Task<int> HandleAsync(int? draftId, ContractDraftCommand command, int accountantId, CancellationToken cancellationToken = default)
    {
        var plan = await new EventBookingPlanner(booking).PlanAsync(command.Contract, VietnamTime.GetVietnamToday(), checkPolicyStamp: false,
            cancellationToken: cancellationToken);
        ContractDraftPolicy.EnsureManager(await booking.IsActiveManagerAsync(command.ManagerId, cancellationToken));
        ContractDraftPolicy.EnsureSlotFree(await booking.IsSlotTakenAsync(plan.Slot.SlotId, plan.EventDate, cancellationToken), false);
        var note = command.Note?.Trim();
        if (note is { Length: > 1000 }) throw new BusinessRuleException("Ghi chú tối đa 1000 ký tự.");

        var now = DateTime.UtcNow;
        ContractDraft draft;
        if (draftId is { } id)
        {
            draft = await store.GetAsync(id, cancellationToken) ?? throw new KeyNotFoundException();
            ContractDraftPolicy.EnsureEditable(draft.Status);
            draft.UpdatedBy = accountantId;
            draft.UpdatedAt = now;
        }
        else
        {
            draft = new ContractDraft { CreatedBy = accountantId, CreatedAt = now };
            store.Add(draft);
        }
        draft.Payload = DraftJson.Write(command.Contract with { DepositAmount = plan.Deposit, BaseValue = plan.ContractValue });
        draft.CoupleName = plan.Customer.Name;
        draft.CustomerEmail = plan.Customer.Email;
        draft.CustomerPhone = plan.Customer.PhoneDigits;
        draft.HallId = plan.Hall.HallId;
        draft.SlotId = plan.Slot.SlotId;
        draft.EventDate = plan.EventDate;
        draft.ContractValue = plan.ContractValue;
        draft.DepositAmount = plan.Deposit;
        draft.ManagerId = command.ManagerId;
        draft.Note = string.IsNullOrEmpty(note) ? null : note;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return draft.ContractDraftId;
    }
}

/// <summary>
/// Use case (accountant): issue the deposit request of a draft with the way the customer pays. The contract is checked again for today, the
/// slot must be free of events and of other held requests; the content is locked, a transfer code (MSKDC…) given and the receiving account
/// copied onto the request. Cash or transfer at the counter: the hall is held until the end of the day. Transfer from home: held for the
/// policy's days (never into the lock period), the signed contract stored now, the customer account created and the customer and the
/// Manager told. Logged.
/// </summary>
public sealed class IssueDepositRequest(IContractDraftStore store, IEventBookingStore booking, IPaymentAccountStore accounts, IPasswordService passwords,
    IEventMessages messages, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<(string Code, string? TemporaryPassword)> HandleAsync(int draftId, IssueDepositCommand command, int accountantId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var draft = await store.GetAsync(draftId, cancellationToken) ?? throw new KeyNotFoundException();
        var account = await accounts.GetActiveAsync(cancellationToken);
        ContractDraftPolicy.EnsureCanIssue(draft.Status, account is not null);
        var option = ContractDraftPolicy.ParseOption(command.Option);
        ContractDraftPolicy.EnsureSignedContractForLaterTransfer(option, command.SignedContract is { Content.Length: > 0 });
        var today = VietnamTime.GetVietnamToday();
        var contract = DraftJson.Read(draft.Payload);
        var plan = await new EventBookingPlanner(booking).PlanAsync(contract, today, checkPolicyStamp: false, cancellationToken: cancellationToken);
        ContractDraftPolicy.EnsureManager(await booking.IsActiveManagerAsync(draft.ManagerId, cancellationToken));
        ContractDraftPolicy.EnsureSlotFree(await booking.IsSlotTakenAsync(plan.Slot.SlotId, plan.EventDate, cancellationToken),
            await store.IsHeldByAnotherAsync(plan.Hall.HallId, plan.Slot.SlotId, plan.EventDate, draft.ContractDraftId, cancellationToken));

        var now = DateTime.UtcNow;
        var prefix = await store.GetPaymentCodePrefixAsync(cancellationToken);
        var code = PaymentCodePolicy.Create(prefix, PaymentKinds.Deposit, await store.NextPaymentSerialAsync(cancellationToken),
            PaymentCodePolicy.NewCheck(RandomNumberGenerator.GetInt32));
        draft.ContractValue = plan.ContractValue;
        draft.DepositAmount = plan.Deposit;
        draft.Issue(accountantId, now, today, option, plan.Policy.DepositTransferDays, plan.Policy.LockDays);
        var request = PaymentRequest.NewDeposit(code, draft.ContractDraftId, plan.Deposit, account!, draft.HoldUntil!.Value, accountantId, now);
        store.Add(request);
        string? temporaryPassword = null;
        if (option == DepositOptions.LaterTransfer)
            temporaryPassword = await DraftCustomerAccount.EnsureAsync(draft, booking, passwords, log, request, unitOfWork, cancellationToken);
        else
            await unitOfWork.SaveChangesAsync(cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.RequestIssued,
            $"Tạo phiếu cọc {code} ({DepositOptions.Label(option)}): {EventStageRules.Vnd(plan.Deposit)} cho {plan.Customer.Name}, giữ {plan.Hall.Name} ({plan.Slot.SlotName} {plan.EventDate:dd/MM/yyyy}) đến {VietnamTime.ConvertUtcToVietnam(draft.HoldUntil.Value):HH:mm dd/MM/yyyy}",
            request.PaymentRequestId, code,
            Detail: new { draftId = draft.ContractDraftId, option, amount = plan.Deposit, contractValue = plan.ContractValue, holdUntil = draft.HoldUntil, transferDays = draft.TransferDays,
                account = PaymentAccountPolicy.Masked(account!.BankName, account.AccountNumber) }));

        if (option == DepositOptions.LaterTransfer)
        {
            await StoreSignedContractAsync(store, log, draft, request, command.SignedContract!, command.Note, accountantId, now, cancellationToken);
            await messages.DepositAwaitingTransferAsync(DraftNotices.Of(draft, request), temporaryPassword, cancellationToken);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (code, temporaryPassword);
    }

    /// <summary>The signed contract kept under the draft (no event yet); it becomes the event's file when the event is created.</summary>
    internal static async Task StoreSignedContractAsync(IContractDraftStore store, IPaymentLog log, ContractDraft draft, PaymentRequest request, UploadedFile file,
        string? note, int accountantId, DateTime now, CancellationToken cancellationToken)
    {
        var signed = await store.StoreDraftEvidenceAsync(draft.ContractDraftId, file, accountantId, cancellationToken);
        store.Add(new PaymentEvidence { Kind = PaymentEvidenceKinds.SignedContract, PaymentRequestId = request.PaymentRequestId, FileId = signed.Id,
            UploadedBy = accountantId, UploaderName = await store.GetUserNameAsync(accountantId, cancellationToken), UploadedAt = now,
            Note = note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 500)] : null });
        log.Write(new PaymentLogEntry(PaymentLogActions.EvidenceAdded, $"Tải ảnh hợp đồng đã ký cho phiếu cọc {request.Code} (trước khi khách chuyển khoản)",
            request.PaymentRequestId, request.Code, Detail: new { draftId = draft.ContractDraftId, file = signed.OriginalName }));
    }
}

/// <summary>
/// Use case (accountant): the way the customer pays was chosen wrongly or the customer changed their mind (e.g. left the counter to transfer
/// from home). Only while no money arrived; same request, same code and QR; the hold is counted again from the issue time, so changing never
/// extends it without end. To "transfer from home" the signed contract must be stored and the customer account is created. Logged with a reason.
/// </summary>
public sealed class ChangeDepositOption(IContractDraftStore store, IEventBookingStore booking, IPasswordService passwords, IEventMessages messages, IPaymentLog log,
    IUnitOfWork unitOfWork)
{
    public async Task<string?> HandleAsync(int draftId, ChangeDepositOptionCommand command, int accountantId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var draft = await store.GetAsync(draftId, cancellationToken) ?? throw new KeyNotFoundException();
        var option = ContractDraftPolicy.ParseOption(command.Option);
        var moneyArrived = await store.GetPaidUnconvertedDepositAsync(draftId, cancellationToken) is not null;
        var (policy, _) = await booking.GetPolicyInForceAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var current = draft.PaymentOption ?? DepositOptions.CounterTransfer;
        var newHold = ContractDraftPolicy.HoldUntil(option, draft.IssuedAt ?? now, draft.TransferDays ?? policy.DepositTransferDays, draft.EventDate, policy.LockDays);
        var reason = ContractDraftPolicy.EnsureCanChangeOption(draft.Status, moneyArrived, current, option, command.Reason, newHold, now);
        var request = await store.GetOpenDepositAsync(draftId, cancellationToken) ?? throw new BusinessRuleException("Không tìm thấy phiếu cọc đang chờ thanh toán.");

        string? temporaryPassword = null;
        if (option == DepositOptions.LaterTransfer)
        {
            var hasSigned = command.SignedContract is { Content.Length: > 0 } || await store.GetSignedContractAsync(request.PaymentRequestId, cancellationToken) is not null;
            ContractDraftPolicy.EnsureSignedContractForLaterTransfer(option, hasSigned);
            if (command.SignedContract is { Content.Length: > 0 } file)
                await IssueDepositRequest.StoreSignedContractAsync(store, log, draft, request, file, null, accountantId, now, cancellationToken);
            draft.TransferDays ??= policy.DepositTransferDays;
        }
        var oldHold = draft.HoldUntil;
        draft.ChangeOption(option, newHold);
        request.MoveHold(newHold);
        if (option == DepositOptions.LaterTransfer)
        {
            temporaryPassword = await DraftCustomerAccount.EnsureAsync(draft, booking, passwords, log, request, unitOfWork, cancellationToken);
            await messages.DepositAwaitingTransferAsync(DraftNotices.Of(draft, request), temporaryPassword, cancellationToken);
        }
        log.Write(new PaymentLogEntry(PaymentLogActions.OptionChanged,
            $"Đổi cách đặt cọc của phiếu {request.Code}: {DepositOptions.Label(current)} → {DepositOptions.Label(option)}, giữ sảnh đến {VietnamTime.ConvertUtcToVietnam(newHold):HH:mm dd/MM/yyyy}. Lý do: {reason}",
            request.PaymentRequestId, request.Code, Detail: new { draftId, from = current, to = option, oldHold, newHold, reason }));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return temporaryPassword;
    }
}

/// <summary>
/// Creates the event from a draft whose deposit request is paid (cash, transfer checked by hand, or SePay): prices and deposit frozen at
/// issue, the customer account (made at issue for a transfer from home, otherwise found or created now), the evidence (new files stored on
/// the event, files kept under the draft attached to it), the bank receipt of the deposit, the draft converted. Logged; the customer told.
/// The caller marks the request paid before, owns the transaction and saves.
/// </summary>
internal sealed class DraftConverter(IContractDraftStore store, IEventBookingStore booking, IPasswordService passwords, IEventMessages messages, IPaymentLog log,
    IUnitOfWork unitOfWork)
{
    public async Task<(string ProjectCode, string? TemporaryPassword)> ConvertAsync(ContractDraft draft, PaymentRequest request, string method, int? actorId,
        UploadedFile? signedContract, UploadedFile? transferProof, string? note, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var plan = await new EventBookingPlanner(booking).PlanAsync(DraftJson.Read(draft.Payload), draft.PriceDay ?? VietnamTime.GetVietnamToday(),
            checkPolicyStamp: false, frozenDeposit: request.Amount, cancellationToken: cancellationToken);
        EventBookingPolicy.EnsureSlotFree(await booking.IsSlotTakenAsync(plan.Slot.SlotId, plan.EventDate, cancellationToken));

        var recordedBy = actorId ?? draft.IssuedBy ?? draft.CreatedBy;
        var today = VietnamTime.GetVietnamToday();
        var paidDay = request.PaidAt is { } paidAt ? DateOnly.FromDateTime(VietnamTime.ConvertUtcToVietnam(paidAt)) : today;
        // Cash: the deposit row is saved paid at once. Transfer: CK_Payment_Paid wants its receipt file, which can only be stored once the
        // event exists, so the row starts due and is recorded paid right after the file is stored (same transaction).
        var (project, account, temporaryPassword) = await new EventCreator(booking, passwords, unitOfWork).CreateAsync(plan, draft.ManagerId, method,
            createdBy: recordedBy, paid: method == PaymentMethods.Cash ? new PaidDeposit(method, recordedBy, paidDay) : null, cancellationToken: cancellationToken);

        var by = actorId is { } actor ? await store.GetUserNameAsync(actor, cancellationToken) : "SePay (tự động)";
        // The Manager chosen in the draft must accept the event within 24 hours; until then only the Accountant can give it to someone else.
        var assignment = ManagerAssignment.Request(project.ProjectId, ManagerAssignmentKinds.Assignment, draft.ManagerId, null, recordedBy, "Giao khi tạo sự kiện từ hợp đồng", now);
        project.AwaitingManagerSince = now;
        booking.Add(assignment);
        await messages.ManagerAssignedAsync(draft.ManagerId, project.ProjectCode, assignment.DueAt, cancellationToken);
        StoredFileView? signed;
        if (signedContract is { Content.Length: > 0 })
        {
            signed = await store.StoreEvidenceAsync(project.ProjectId, signedContract, recordedBy, cancellationToken);
            store.Add(new PaymentEvidence { Kind = PaymentEvidenceKinds.SignedContract, PaymentRequestId = request.PaymentRequestId, FileId = signed.Id,
                UploadedBy = actorId, UploaderName = by, UploadedAt = now, Note = note?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 500)] : null });
        }
        else signed = await store.GetSignedContractAsync(request.PaymentRequestId, cancellationToken)
            ?? throw new BusinessRuleException("Hãy tải lên ảnh hợp đồng khách đã ký.");
        await store.AttachDraftFilesAsync(request.PaymentRequestId, project.ProjectId, cancellationToken);
        var receipt = signed;
        if (transferProof is { Content.Length: > 0 } proof)
        {
            receipt = await store.StoreEvidenceAsync(project.ProjectId, proof, recordedBy, cancellationToken);
            store.Add(new PaymentEvidence { Kind = PaymentEvidenceKinds.TransferProof, PaymentRequestId = request.PaymentRequestId, FileId = receipt.Id,
                UploadedBy = actorId, UploaderName = by, UploadedAt = now });
        }
        if (method == PaymentMethods.Bank)
            // The transfer screenshot, or (SePay confirmed, no screenshot) the signed contract, is the deposit's receipt.
            project.Payments.First(p => p.PaymentType == PaymentKinds.Deposit).RecordBankReceipt(receipt.StorageKey, receipt.OriginalName, receipt.ContentType, recordedBy, paidDay);
        request.ProjectId = project.ProjectId;
        draft.MarkConverted(project.ProjectId, now);

        log.Write(new PaymentLogEntry(PaymentLogActions.Paid,
            $"Phiếu cọc {request.Code} đã thanh toán; tạo sự kiện {project.ProjectCode} cho {account.FullName}{(actorId is null ? " (tự động khi SePay báo tiền về)" : "")}",
            request.PaymentRequestId, request.Code, ProjectId: project.ProjectId,
            Detail: new { projectCode = project.ProjectCode, managerId = draft.ManagerId, newCustomerAccount = temporaryPassword is not null, option = draft.PaymentOption, automatic = actorId is null }));
        await messages.EventBookedAsync(new EventParty(project.ProjectId, project.ProjectCode, project.Status, project.EventDate, account.UserId, account.FullName, account.Email),
            depositPaid: true, temporaryPassword, cancellationToken);
        return (project.ProjectCode, temporaryPassword);
    }
}

/// <summary>
/// Use case (accountant): the deposit is paid. Cash collected by the accountant, or a transfer checked by hand (screenshot required), or
/// a transfer SePay already matched. The signed contract photo is required unless it was stored at issue (transfer from home). Then the
/// event is created (<see cref="DraftConverter"/>). Logged.
/// </summary>
public sealed class ConfirmDeposit(IContractDraftStore store, IEventBookingStore booking, IPasswordService passwords, IEventMessages messages, IPaymentLog log,
    IUnitOfWork unitOfWork)
{
    public async Task<(string ProjectCode, string? TemporaryPassword)> HandleAsync(int draftId, ConfirmDepositCommand command, int accountantId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var draft = await store.GetAsync(draftId, cancellationToken) ?? throw new KeyNotFoundException();
        var now = DateTime.UtcNow;
        // Money already reported by SePay: only the signed contract may be missing, and the hold no longer matters.
        var bankPaid = await store.GetPaidUnconvertedDepositAsync(draft.ContractDraftId, cancellationToken);
        var request = bankPaid ?? await store.GetOpenDepositAsync(draft.ContractDraftId, cancellationToken);
        var hasSigned = command.SignedContract is { Content.Length: > 0 }
            || (request is not null && await store.GetSignedContractAsync(request.PaymentRequestId, cancellationToken) is not null);
        ContractDraftPolicy.EnsureCanConfirm(draft.Status, bankPaid is null ? draft.HoldUntil : null, now, hasSigned);
        if (request is null) throw new BusinessRuleException("Không tìm thấy phiếu cọc đang chờ thanh toán.");
        var method = bankPaid is not null ? PaymentMethods.Bank : command.Method?.Trim() switch
        {
            PaymentMethods.Cash => PaymentMethods.Cash,
            PaymentMethods.Bank => PaymentMethods.Bank,
            _ => throw new BusinessRuleException("Hãy chọn thu tiền mặt hoặc chuyển khoản.")
        };
        if (bankPaid is null && method == PaymentMethods.Bank && command.TransferProof is not { Content.Length: > 0 })
            throw new BusinessRuleException("Chuyển khoản cần ảnh xác nhận chuyển khoản.");

        if (bankPaid is null)
        {
            if (method == PaymentMethods.Cash) request.ConfirmCash(accountantId, now);
            else request.ConfirmTransferByHand(accountantId, now);
        }
        var amount = EventStageRules.Vnd(request.Amount);
        var by = await store.GetUserNameAsync(accountantId, cancellationToken);
        if (bankPaid is null)
            log.Write(new PaymentLogEntry(method == PaymentMethods.Cash ? PaymentLogActions.CashCollected : PaymentLogActions.ManualConfirmed,
                method == PaymentMethods.Cash ? $"Thu tiền mặt {amount} cho phiếu cọc {request.Code} (người thu: {by})"
                    : $"Xác nhận tay chuyển khoản {amount} cho phiếu cọc {request.Code}, chờ đối chiếu SePay",
                request.PaymentRequestId, request.Code, Detail: new { method, amount = request.Amount, note = command.Note }));
        else if (command.SignedContract is { Content.Length: > 0 })
            log.Write(new PaymentLogEntry(PaymentLogActions.EvidenceAdded, $"Tải ảnh hợp đồng đã ký cho phiếu cọc {request.Code} (tiền đã được SePay xác nhận)",
                request.PaymentRequestId, request.Code, Detail: new { note = command.Note }));

        var result = await new DraftConverter(store, booking, passwords, messages, log, unitOfWork).ConvertAsync(draft, request, method, accountantId,
            command.SignedContract, bankPaid is null ? command.TransferProof : null, command.Note, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}

/// <summary>
/// Use case (after a SePay match): the deposit of a transfer from home is paid and its signed contract was stored at issue, so the event is
/// created without the accountant. Nothing happens when the contract is still missing (counter transfer: the accountant uploads it).
/// Returns the event code, or null when nothing was created. A failure (e.g. the slot was taken meanwhile) throws: the caller records it
/// with <see cref="RecordAutoConvertFailure"/> in a fresh scope, and the accountant creates the event by hand.
/// </summary>
public sealed class ConvertPaidDeposit(IContractDraftStore store, IEventBookingStore booking, IPasswordService passwords, IEventMessages messages, IPaymentLog log,
    IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task<string?> HandleAsync(int draftId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var draft = await store.GetAsync(draftId, cancellationToken);
        if (draft is null || draft.Status != ContractDraftStatus.Issued) return null;
        var request = await store.GetPaidUnconvertedDepositAsync(draftId, cancellationToken);
        if (request is null || await store.GetSignedContractAsync(request.PaymentRequestId, cancellationToken) is null) return null;

        var (projectCode, _) = await new DraftConverter(store, booking, passwords, messages, log, unitOfWork).ConvertAsync(draft, request, PaymentMethods.Bank, null,
            null, null, null, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(draftId, request.Code, "Converted", $"Đã tạo sự kiện {projectCode} cho {draft.CoupleName} (tiền cọc đã về).",
            draft.CustomerUserId, draft.ManagerId), cancellationToken);
        return projectCode;
    }
}

/// <summary>Use case: the event of a paid transfer from home could not be created by itself: logged and pushed to the accountant screens.</summary>
public sealed class RecordAutoConvertFailure(IContractDraftStore store, IPaymentLog log, IPaymentNotifier notifier, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(int draftId, string reason, CancellationToken cancellationToken = default)
    {
        var draft = await store.GetAsync(draftId, cancellationToken);
        var request = await store.GetPaidUnconvertedDepositAsync(draftId, cancellationToken);
        log.Write(new PaymentLogEntry(PaymentLogActions.AutoConvertFailed,
            $"Tiền cọc đã về nhưng chưa tự tạo được sự kiện cho {draft?.CoupleName ?? $"hợp đồng #{draftId}"}: {reason}. Kế toán mở hợp đồng để tạo sự kiện.",
            request?.PaymentRequestId, request?.Code, Detail: new { draftId, reason }));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await notifier.PaymentChangedAsync(new PaymentChange(draftId, request?.Code, "Issue", $"Chưa tự tạo được sự kiện cho phiếu {request?.Code}: {reason}"), cancellationToken);
    }
}

/// <summary>Use case (accountant): cancel a draft and its open deposit request (the slot is freed). Logged.</summary>
public sealed class CancelContractDraft(IContractDraftStore store, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task HandleAsync(int draftId, string? reason, int accountantId, CancellationToken cancellationToken = default)
    {
        var draft = await store.GetAsync(draftId, cancellationToken) ?? throw new KeyNotFoundException();
        var clean = ContractDraftPolicy.EnsureCancelReason(draft.Status, reason);
        if (await store.GetPaidUnconvertedDepositAsync(draftId, cancellationToken) is not null)
            throw new BusinessRuleException("Khách đã chuyển tiền cọc cho hợp đồng này nên không hủy được. Hãy tải ảnh hợp đồng để tạo sự kiện, hoặc ghi vấn đề thanh toán để hoàn tiền.");
        var now = DateTime.UtcNow;
        var request = await store.GetOpenDepositAsync(draftId, cancellationToken);
        request?.Cancel(CancelKinds.Manual, clean, accountantId, now);
        draft.Cancel(clean, accountantId, now);
        if (request is not null)
            log.Write(new PaymentLogEntry(PaymentLogActions.Cancelled, $"Hủy phiếu cọc {request.Code}: {clean}", request.PaymentRequestId, request.Code,
                Detail: new { draftId, reason = clean }));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Use case (job, every 15 minutes): issued deposit requests past their hold and its grace period are cancelled, the slot freed. A customer
/// who was to transfer from home and the Manager are told (the customer keeps the account to see it and call the centre). Logged.
/// </summary>
public sealed class ExpireDepositRequests(IContractDraftStore store, IEventMessages messages, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<int> HandleAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expired = await store.GetIssuedHeldBeforeAsync(now - ContractDraftPolicy.Grace, cancellationToken);
        foreach (var draft in expired)
        {
            var request = await store.GetOpenDepositAsync(draft.ContractDraftId, cancellationToken);
            const string reason = "Hết hạn giữ sảnh mà chưa nhận được tiền cọc.";
            request?.Cancel(CancelKinds.Expired, reason, null, now);
            draft.Cancel(reason, null, now);
            if (request is null) continue;
            log.Write(new PaymentLogEntry(PaymentLogActions.Expired, $"Phiếu cọc {request.Code} hết hạn giữ sảnh, đã hủy và nhả sảnh", request.PaymentRequestId,
                request.Code, Detail: new { draftId = draft.ContractDraftId, holdUntil = draft.HoldUntil, option = draft.PaymentOption }));
            if (draft.PaymentOption == DepositOptions.LaterTransfer) await messages.DepositExpiredAsync(DraftNotices.Of(draft, request), cancellationToken);
        }
        if (expired.Count > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        return expired.Count;
    }
}

/// <summary>Use case (same job): a customer transferring from home with less than a day left is reminded once. Logged.</summary>
public sealed class RemindDepositTransfers(IContractDraftStore store, IEventMessages messages, IPaymentLog log, IUnitOfWork unitOfWork)
{
    public async Task<int> HandleAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var due = await store.GetTransfersToRemindAsync(now, now + ContractDraftPolicy.ReminderBefore, cancellationToken);
        var count = 0;
        foreach (var draft in due)
        {
            if (!ContractDraftPolicy.NeedsReminder(draft.PaymentOption, draft.HoldUntil, draft.TransferRemindedAt, now)) continue;
            var request = await store.GetOpenDepositAsync(draft.ContractDraftId, cancellationToken);
            if (request is null) continue;
            draft.TransferRemindedAt = now;
            await messages.DepositTransferReminderAsync(DraftNotices.Of(draft, request), cancellationToken);
            log.Write(new PaymentLogEntry(PaymentLogActions.TransferReminded,
                $"Nhắc khách {draft.CoupleName} chuyển khoản cọc {request.Code} trước {VietnamTime.ConvertUtcToVietnam(draft.HoldUntil!.Value):HH:mm dd/MM/yyyy}",
                request.PaymentRequestId, request.Code, Detail: new { draftId = draft.ContractDraftId }));
            count++;
        }
        if (count > 0) await unitOfWork.SaveChangesAsync(cancellationToken);
        return count;
    }
}
