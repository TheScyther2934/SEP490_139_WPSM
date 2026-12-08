using Application.Persistence;
using Application.UseCases.ContractDrafts;
using Application.UseCases.EventBooking;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Auditing;
using Infrastructure.Email;
using Infrastructure.Identity;
using Infrastructure.Persistence;
using Infrastructure.UseCases;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace Tests;

/// <summary>
/// Step 2 of the payment flow: the accountant drafts the contract, issues the deposit request (slot held 3 days), confirms the payment with
/// the signed contract photo, and only then the event and the customer account exist. Cancel and expiry free the slot.
/// </summary>
public sealed class ContractDraftTests : IDisposable
{
    private const int AccountantId = 4, ManagerId = 2;
    private static DateOnly Today => VietnamTime.GetVietnamToday();
    private readonly WpsmDbContext _db = TestFixtures.NewDb();
    private readonly TestFixtures.RecordingEmailOutbox _outbox = new();
    private readonly PasswordService _passwords = new(new PasswordHasher<User>());
    private readonly FakeFiles _files = new();

    public ContractDraftTests()
    {
        var inactive = TestFixtures.NewUser(5, "Manager", "off@test.local", "Quản lý nghỉ");
        inactive.Status = "Inactive";
        _db.Users.AddRange(TestFixtures.NewUser(ManagerId, "Manager", "manager@test.local", "Quản lý Minh"),
            TestFixtures.NewUser(AccountantId, "Admin", "ketoan@test.local", "Kế toán Lan"), inactive);
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.Add(TestFixtures.NewSlot());
        _db.ServiceCatalogItems.AddRange(
            TestFixtures.NewCatalogItem(10, "Thuê sảnh", "Hall", "Gói", 30_000_000m),
            TestFixtures.NewCatalogItem(11, "Thực đơn", "Catering", "Bàn", 3_500_000m));
        _db.PriceFrames.Add(TestFixtures.NewFrame(11, 3_000_000m, 4_000_000m, updatedBy: AccountantId, from: Today.AddDays(-30)));
        _db.PaymentAccounts.Add(new PaymentAccount { PaymentAccountId = 1, BankBin = "970422", BankName = "MB Bank", AccountNumber = "0123453888",
            AccountHolder = "NGUYEN QUOC CUONG", IsActive = true, CreatedBy = AccountantId, CreatedAt = DateTime.UtcNow });
        _db.SaveChanges();
        _files.Db = _db;
    }

    public void Dispose() => _db.Dispose();

    /// <summary>The real store, but the code serial without a database sequence (InMemory has none).</summary>
    private sealed class TestStore(WpsmDbContext db, Application.Persistence.IFileService files) : IContractDraftStore
    {
        private readonly ContractDraftStore _inner = new(db, files);
        private static long _serial;
        public Task<ContractDraft?> GetAsync(int id, CancellationToken ct = default) => _inner.GetAsync(id, ct);
        public void Add(ContractDraft draft) => _inner.Add(draft);
        public Task<bool> IsHeldByAnotherAsync(int h, int s, DateOnly d, int except, CancellationToken ct = default) => _inner.IsHeldByAnotherAsync(h, s, d, except, ct);
        public Task<PaymentRequest?> GetOpenDepositAsync(int id, CancellationToken ct = default) => _inner.GetOpenDepositAsync(id, ct);
        public Task<PaymentRequest?> GetPaidUnconvertedDepositAsync(int id, CancellationToken ct = default) => _inner.GetPaidUnconvertedDepositAsync(id, ct);
        public void Add(PaymentRequest request) => _inner.Add(request);
        public void Add(PaymentEvidence evidence) => _inner.Add(evidence);
        public Task<long> NextPaymentSerialAsync(CancellationToken ct = default) => Task.FromResult(Interlocked.Increment(ref _serial));
        public Task<string> GetPaymentCodePrefixAsync(CancellationToken ct = default) => _inner.GetPaymentCodePrefixAsync(ct);
        public Task<StoredFileView> StoreEvidenceAsync(int projectId, UploadedFile file, int by, CancellationToken ct = default) => _inner.StoreEvidenceAsync(projectId, file, by, ct);
        public Task<IReadOnlyList<ContractDraft>> GetIssuedHeldBeforeAsync(DateTime before, CancellationToken ct = default) => _inner.GetIssuedHeldBeforeAsync(before, ct);
        public Task<string> GetUserNameAsync(int id, CancellationToken ct = default) => _inner.GetUserNameAsync(id, ct);
        public Task<StoredFileView> StoreDraftEvidenceAsync(int draftId, UploadedFile file, int by, CancellationToken ct = default) => _inner.StoreDraftEvidenceAsync(draftId, file, by, ct);
        public Task<StoredFileView?> GetSignedContractAsync(int requestId, CancellationToken ct = default) => _inner.GetSignedContractAsync(requestId, ct);
        public Task AttachDraftFilesAsync(int requestId, int projectId, CancellationToken ct = default) => _inner.AttachDraftFilesAsync(requestId, projectId, ct);
        public Task<IReadOnlyList<ContractDraft>> GetTransfersToRemindAsync(DateTime now, DateTime before, CancellationToken ct = default) => _inner.GetTransfersToRemindAsync(now, before, ct);
    }

    private sealed class FakeFiles : Application.Persistence.IFileService
    {
        public int Stored { get; private set; }
        public Task<StoredFileView> StoreAsync(int projectId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default)
        {
            Stored++;
            return Task.FromResult(new StoredFileView(Guid.NewGuid(), purpose, originalName, "image/jpeg", content.Length, DateTime.UtcNow) { StorageKey = $"test/{Stored}.jpg" });
        }
        /// <summary>Records the file in StoredFiles like the real service (no event yet), so evidence can point to it.</summary>
        public WpsmDbContext? Db { get; set; }
        public async Task<StoredFileView> StoreForDraftAsync(int draftId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default)
        {
            Stored++;
            var file = new StoredFile { FileId = Guid.NewGuid(), Purpose = purpose, StorageKey = $"contract-drafts/{draftId}/{Stored}.jpg", OriginalName = originalName,
                ContentType = "image/jpeg", SizeBytes = content.Length, UploadedBy = uploadedBy, UploadedAt = DateTime.UtcNow };
            Db!.StoredFiles.Add(file);
            await Db.SaveChangesAsync(ct);
            return new StoredFileView(file.FileId, purpose, originalName, file.ContentType, file.SizeBytes, file.UploadedAt) { StorageKey = file.StorageKey };
        }
        public async Task<StoredFileView> StoreForPaymentIssueAsync(int issueId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default)
        {
            Stored++;
            var file = new StoredFile { FileId = Guid.NewGuid(), Purpose = purpose, StorageKey = $"payment-issues/{issueId}/{Stored}.jpg", OriginalName = originalName,
                ContentType = "image/jpeg", SizeBytes = content.Length, UploadedBy = uploadedBy, UploadedAt = DateTime.UtcNow };
            Db!.StoredFiles.Add(file);
            await Db.SaveChangesAsync(ct);
            return new StoredFileView(file.FileId, purpose, originalName, file.ContentType, file.SizeBytes, file.UploadedAt) { StorageKey = file.StorageKey };
        }
        public Task<StoredFileView?> UploadAsync(FileUploadCommand command, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<SignedFileUrl?> GetSignedUrlAsync(Guid fileId, int userId, string? role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<FileContent?> OpenSignedAsync(Guid fileId, long expires, string signature, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<FileContent?> OpenAsync(string storageKey, string contentType, string fileName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class Actor : IAuditActor
    {
        public int? UserId => AccountantId;
        public string? Name => "Kế toán Lan";
        public string? Email => null;
        public string? Role => "Admin";
        public string? IpAddress => "203.0.113.9";
    }

    private TestStore Store() => new(_db, _files);
    private EventBookingStore Booking() => new(_db);
    private PaymentLogWriter Log() => new(_db, new Actor());
    private SaveContractDraft Save() => new(Store(), Booking(), new UnitOfWork(_db));
    private EventMessages Messages() => new(_db, _outbox, new EmailOptions { PublicBaseUrl = "http://test.local" });
    private IssueDepositRequest Issue() => new(Store(), Booking(), new PaymentAccountStore(_db), _passwords, Messages(), Log(), new UnitOfWork(_db));
    private async Task<string> IssueAsync(int id, string option = DepositOptions.CounterTransfer, UploadedFile? signed = null) =>
        (await Issue().HandleAsync(id, new IssueDepositCommand(option, signed), AccountantId)).Code;
    private ChangeDepositOption Change() => new(Store(), Booking(), _passwords, Messages(), Log(), new UnitOfWork(_db));
    private ConfirmDeposit Confirm() => new(Store(), Booking(), _passwords, Messages(), Log(), new UnitOfWork(_db));
    private ConvertPaidDeposit Convert() => new(Store(), Booking(), _passwords, Messages(), Log(), new NullNotifier(), new UnitOfWork(_db));

    private sealed class NullNotifier : Application.UseCases.Payments.IPaymentNotifier
    {
        public List<Application.UseCases.Payments.PaymentChange> Changes { get; } = [];
        public Task PaymentChangedAsync(Application.UseCases.Payments.PaymentChange change, CancellationToken ct = default) { Changes.Add(change); return Task.CompletedTask; }
    }

    private static ContractDraftCommand Draft(string email = "anh@test.vn", int daysAway = 40, int managerId = ManagerId) =>
        new(new CreateProjectCommand("Ánh & Minh", email, "0912345678", "Sảnh Hoàng Gia", "tối", Today.AddDays(daysAway), 0, 0, "Bank", null,
            [new(11, "Thực đơn chay", 20, 3_500_000m)]), managerId, "Khách muốn thêm hoa cưới");

    private static UploadedFile Photo(string name = "hop-dong.jpg") => new(name, [1, 2, 3]);

    [Fact]
    public async Task A_draft_holds_nothing_and_neither_creates_an_event_nor_an_account()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);

        var draft = _db.ContractDrafts.Single();
        Assert.Equal(ContractDraftStatus.Draft, draft.Status);
        Assert.Equal(50_000_000m + 70_000_000m, draft.ContractValue); // hall + 20 tables
        Assert.Equal(36_000_000m, draft.DepositAmount); // 30 %
        Assert.Empty(_db.WeddingProjects);
        Assert.DoesNotContain(_db.Users, u => u.Email == "anh@test.vn");
        Assert.Empty(_db.PaymentRequests);

        // Still a draft: editable; an inactive Manager is refused.
        await Save().HandleAsync(id, Draft(daysAway: 45), AccountantId);
        Assert.Equal(Today.AddDays(45), _db.ContractDrafts.Single().EventDate);
        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(id, Draft(managerId: 5), AccountantId));
    }

    [Fact]
    public async Task Issuing_locks_the_draft_holds_the_slot_and_gives_a_deposit_code_and_a_copy_of_the_account()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        var other = await Save().HandleAsync(null, Draft("khac@test.vn"), AccountantId);

        var code = await IssueAsync(id);

        Assert.Matches("^MSKDC[0-9]{8}[A-Z0-9]{4}$", code);
        var draft = _db.ContractDrafts.Single(d => d.ContractDraftId == id);
        Assert.Equal(ContractDraftStatus.Issued, draft.Status);
        // At the counter: held until the end of this Vietnam day only.
        Assert.Equal(DepositOptions.CounterTransfer, draft.PaymentOption);
        Assert.Equal(VietnamTime.ConvertVietnamToUtc(Today.AddDays(1), TimeOnly.MinValue), draft.HoldUntil);
        var request = _db.PaymentRequests.Single();
        Assert.Equal((PaymentKinds.Deposit, PaymentRequestStatus.Issued, 36_000_000m, "0123453888", (int?)null),
            (request.Kind, request.Status, request.Amount, request.AccountNumber, request.ProjectId));
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.RequestIssued && l.PaymentCode == code);

        await Assert.ThrowsAsync<BusinessRuleException>(() => Save().HandleAsync(id, Draft(), AccountantId)); // locked
        await Assert.ThrowsAsync<BusinessRuleException>(() => IssueAsync(other)); // same slot held
    }

    [Fact]
    public async Task Without_a_receiving_account_no_request_can_be_issued()
    {
        _db.PaymentAccounts.Single().IsActive = false;
        _db.SaveChanges();
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        var refused = await Assert.ThrowsAsync<BusinessRuleException>(() => IssueAsync(id));
        Assert.Contains("tài khoản nhận tiền", refused.Message);
    }

    [Fact]
    public async Task Confirming_cash_needs_the_signed_contract_then_creates_the_event_the_account_and_a_paid_deposit()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        var code = await IssueAsync(id);

        await Assert.ThrowsAsync<BusinessRuleException>(() => Confirm().HandleAsync(id, new ConfirmDepositCommand("Cash", null, null, null), AccountantId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Confirm().HandleAsync(id, new ConfirmDepositCommand("Bank", Photo(), null, null), AccountantId));
        Assert.Empty(_db.WeddingProjects);

        var (projectCode, password) = await Confirm().HandleAsync(id, new ConfirmDepositCommand("Cash", Photo(), null, "Khách đưa tiền mặt tại quầy"), AccountantId);

        var project = _db.WeddingProjects.Single();
        Assert.Equal(projectCode, project.ProjectCode);
        Assert.Equal((ManagerId, AccountantId, EventStatus.Adjusting), (project.ManagerId, project.CreatedBy, project.Status));
        var deposit = _db.Payments.Single(p => p.ProjectId == project.ProjectId && p.PaymentType == "Deposit");
        Assert.Equal(("Paid", "Cash", (int?)AccountantId, (decimal?)36_000_000m), (deposit.Status, deposit.PaymentMethod, deposit.RecordedBy, deposit.Amount));
        Assert.NotNull(password);
        Assert.Contains(_outbox.Messages, m => m.To == "anh@test.vn");
        var request = _db.PaymentRequests.Single();
        Assert.Equal((PaymentRequestStatus.Paid, PaymentMethods.Cash, (int?)project.ProjectId, BankVerification.NotRequired),
            (request.Status, request.PaidMethod, request.ProjectId, request.BankVerification));
        Assert.Equal(ContractDraftStatus.Converted, _db.ContractDrafts.Single().Status);
        Assert.Single(_db.PaymentEvidences, e => e.Kind == PaymentEvidenceKinds.SignedContract);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.CashCollected && l.PaymentCode == code);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.Paid && l.ProjectId == project.ProjectId);

        await Assert.ThrowsAsync<BusinessRuleException>(() => Confirm().HandleAsync(id, new ConfirmDepositCommand("Cash", Photo(), null, null), AccountantId));
    }

    [Fact]
    public async Task A_transfer_confirmed_by_hand_keeps_its_screenshot_and_awaits_the_bank_match()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        await IssueAsync(id);

        await Confirm().HandleAsync(id, new ConfirmDepositCommand("Bank", Photo(), Photo("chuyen-khoan.png"), null), AccountantId);

        var request = _db.PaymentRequests.Single();
        Assert.Equal((PaymentMethods.Bank, BankVerification.AwaitingBank), (request.PaidMethod, request.BankVerification));
        Assert.Equal(2, _db.PaymentEvidences.Count());
        Assert.Equal(2, _files.Stored);
        Assert.NotNull(_db.Payments.Single(p => p.PaymentType == "Deposit").ReceiptFilePath);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.ManualConfirmed);
    }

    [Fact]
    public async Task Cancelling_or_expiring_frees_the_slot_for_another_request()
    {
        var first = await Save().HandleAsync(null, Draft(), AccountantId);
        var second = await Save().HandleAsync(null, Draft("khac@test.vn"), AccountantId);
        await IssueAsync(first);

        await Assert.ThrowsAsync<BusinessRuleException>(() => new CancelContractDraft(Store(), Log(), new UnitOfWork(_db)).HandleAsync(first, "x", AccountantId));
        await new CancelContractDraft(Store(), Log(), new UnitOfWork(_db)).HandleAsync(first, "Khách đổi ý, không cọc", AccountantId);
        Assert.Equal(PaymentRequestStatus.Cancelled, _db.PaymentRequests.Single().Status);

        await IssueAsync(second);
        // The hold ran out (3 days + 2 h grace): the job cancels it.
        _db.ContractDrafts.Single(d => d.ContractDraftId == second).HoldUntil = DateTime.UtcNow.AddHours(-3);
        _db.SaveChanges();
        await Assert.ThrowsAsync<BusinessRuleException>(() => Confirm().HandleAsync(second, new ConfirmDepositCommand("Cash", Photo(), null, null), AccountantId));
        var expired = await new ExpireDepositRequests(Store(), Messages(), Log(), new UnitOfWork(_db)).HandleAsync();

        Assert.Equal(1, expired);
        Assert.Equal(ContractDraftStatus.Cancelled, _db.ContractDrafts.Single(d => d.ContractDraftId == second).Status);
        Assert.Contains(_db.PaymentRequests, r => r.CancelKind == CancelKinds.Expired);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.Expired && l.ActorRole == "Admin");
        Assert.Empty(_db.WeddingProjects);
    }

    /// <summary>What MatchBankTransaction does when SePay reports the exact amount for the code.</summary>
    private void SepayPays(string code)
    {
        var request = _db.PaymentRequests.Single(r => r.Code == code);
        request.Status = PaymentRequestStatus.Paid;
        request.PaidMethod = PaymentMethods.Bank;
        request.ReceivedAmount = request.Amount;
        request.PaidAt = DateTime.UtcNow;
        request.BankVerification = BankVerification.Verified;
        _db.SaveChanges();
    }

    [Fact]
    public async Task Transfer_from_home_needs_the_signed_contract_creates_the_account_at_once_and_holds_for_the_policy_days()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        await Assert.ThrowsAsync<BusinessRuleException>(() => IssueAsync(id, DepositOptions.LaterTransfer));
        Assert.Empty(_db.PaymentRequests);

        var before = DateTime.UtcNow;
        var code = await IssueAsync(id, DepositOptions.LaterTransfer, Photo());

        var draft = _db.ContractDrafts.Single();
        Assert.Equal((DepositOptions.LaterTransfer, (int?)3), (draft.PaymentOption, draft.TransferDays));
        Assert.InRange(draft.HoldUntil!.Value, before.AddDays(3).AddSeconds(-5), DateTime.UtcNow.AddDays(3).AddSeconds(5));
        var customer = _db.Users.Single(u => u.Email == "anh@test.vn");
        Assert.Equal((customer.UserId, "Customer"), (draft.CustomerUserId!.Value, customer.Role));
        Assert.Empty(_db.WeddingProjects); // the event waits for the money
        var signed = _db.PaymentEvidences.Single(e => e.Kind == PaymentEvidenceKinds.SignedContract);
        Assert.Null(_db.StoredFiles.Single(f => f.FileId == signed.FileId).ProjectId);
        Assert.Contains(_outbox.Messages, m => m.To == "anh@test.vn" && m.Kind == "Credentials" && m.Subject.Contains("chuyển khoản"));
        Assert.Contains(_db.Notifications, n => n.RecipientId == ManagerId && n.Message.Contains("chờ khách chuyển khoản"));
        Assert.Contains(_db.Notifications, n => n.RecipientId == customer.UserId && n.Message.Contains(code));
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.CustomerAccountCreated);
    }

    [Fact]
    public async Task When_the_money_of_a_transfer_from_home_arrives_the_event_is_created_by_itself_for_the_same_account()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        var code = await IssueAsync(id, DepositOptions.LaterTransfer, Photo());
        var customerId = _db.ContractDrafts.Single().CustomerUserId!.Value;
        var mails = _outbox.Messages.Count;

        // Not paid yet: nothing to convert.
        Assert.Null(await Convert().HandleAsync(id));
        SepayPays(code);
        var projectCode = await Convert().HandleAsync(id);

        var project = _db.WeddingProjects.Single();
        Assert.Equal((projectCode, customerId, ManagerId), (project.ProjectCode, project.CustomerId, project.ManagerId));
        Assert.Equal(ContractDraftStatus.Converted, _db.ContractDrafts.Single().Status);
        var deposit = _db.Payments.Single(p => p.ProjectId == project.ProjectId && p.PaymentType == "Deposit");
        Assert.Equal(("Paid", "Bank"), (deposit.Status, deposit.PaymentMethod));
        Assert.NotNull(deposit.ReceiptFilePath); // the signed contract stands for the receipt
        Assert.All(_db.StoredFiles, f => Assert.Equal(project.ProjectId, f.ProjectId)); // files moved to the event
        Assert.DoesNotContain(_outbox.Messages.Skip(mails), m => m.Kind == "Credentials"); // no second password
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.Paid && l.ProjectId == project.ProjectId);
        Assert.Null(await Convert().HandleAsync(id)); // once only
    }

    [Fact]
    public async Task A_counter_transfer_paid_by_SePay_still_waits_for_the_accountant_to_upload_the_signed_contract()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        var code = await IssueAsync(id, DepositOptions.CounterTransfer);
        SepayPays(code);

        Assert.Null(await Convert().HandleAsync(id));
        Assert.Empty(_db.WeddingProjects);
        await Confirm().HandleAsync(id, new ConfirmDepositCommand(null, Photo(), null, null), AccountantId);
        Assert.Single(_db.WeddingProjects);
    }

    [Fact]
    public async Task The_hold_from_home_never_reaches_into_the_lock_period()
    {
        _db.PolicyConfigs.Add(PolicyConfig.Create(EventPolicy.Keys.DepositTransferDays, 10, Today.AddDays(-1), AccountantId, DateTime.UtcNow));
        _db.SaveChanges();
        var id = await Save().HandleAsync(null, Draft(daysAway: 16), AccountantId);

        await IssueAsync(id, DepositOptions.LaterTransfer, Photo());

        // Event in 16 days, lock 10 days before: the hold stops at the start of day 6, not after 10 days.
        var draft = _db.ContractDrafts.Single();
        Assert.Equal(10, draft.TransferDays);
        Assert.Equal(VietnamTime.ConvertVietnamToUtc(Today.AddDays(6), TimeOnly.MinValue), draft.HoldUntil);
    }

    [Fact]
    public async Task The_way_to_pay_can_be_changed_with_a_reason_until_the_money_arrives()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        var code = await IssueAsync(id, DepositOptions.Cash);
        var issuedAt = _db.ContractDrafts.Single().IssuedAt!.Value;

        await Assert.ThrowsAsync<BusinessRuleException>(() => Change().HandleAsync(id, new ChangeDepositOptionCommand(DepositOptions.CounterTransfer, "x"), AccountantId));
        await Assert.ThrowsAsync<BusinessRuleException>(() => Change().HandleAsync(id, new ChangeDepositOptionCommand(DepositOptions.Cash, "Bấm nhầm lựa chọn"), AccountantId));
        // From home needs the signed contract.
        await Assert.ThrowsAsync<BusinessRuleException>(() => Change().HandleAsync(id, new ChangeDepositOptionCommand(DepositOptions.LaterTransfer, "Khách về nhà chuyển"), AccountantId));

        await Change().HandleAsync(id, new ChangeDepositOptionCommand(DepositOptions.LaterTransfer, "Khách về nhà chuyển", Photo()), AccountantId);

        var draft = _db.ContractDrafts.Single();
        var request = _db.PaymentRequests.Single();
        Assert.Equal((DepositOptions.LaterTransfer, code), (draft.PaymentOption, request.Code)); // same request, same QR
        Assert.Equal(issuedAt.AddDays(3), draft.HoldUntil); // counted from the issue time
        Assert.Equal(draft.HoldUntil, request.HoldUntil);
        Assert.NotNull(draft.CustomerUserId);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.OptionChanged && l.Message.Contains("Khách về nhà chuyển"));

        // Back to the counter: the account stays.
        await Change().HandleAsync(id, new ChangeDepositOptionCommand(DepositOptions.CounterTransfer, "Khách quay lại quầy"), AccountantId);
        Assert.NotNull(_db.ContractDrafts.Single().CustomerUserId);

        SepayPays(code);
        await Assert.ThrowsAsync<BusinessRuleException>(() => Change().HandleAsync(id, new ChangeDepositOptionCommand(DepositOptions.Cash, "Đổi sau khi tiền về"), AccountantId));
    }

    [Fact]
    public async Task A_customer_transferring_from_home_is_reminded_once_then_told_when_the_hold_ran_out()
    {
        var id = await Save().HandleAsync(null, Draft(), AccountantId);
        await IssueAsync(id, DepositOptions.LaterTransfer, Photo());
        var customerId = _db.ContractDrafts.Single().CustomerUserId!.Value;
        var remind = new RemindDepositTransfers(Store(), Messages(), Log(), new UnitOfWork(_db));

        Assert.Equal(0, await remind.HandleAsync()); // three days left
        _db.ContractDrafts.Single().HoldUntil = DateTime.UtcNow.AddHours(10);
        _db.SaveChanges();
        Assert.Equal(1, await remind.HandleAsync());
        Assert.Equal(0, await remind.HandleAsync()); // once
        Assert.Contains(_outbox.Messages, m => m.Subject.StartsWith("Nhắc chuyển khoản"));

        _db.ContractDrafts.Single().HoldUntil = DateTime.UtcNow.AddHours(-3);
        _db.SaveChanges();
        await new ExpireDepositRequests(Store(), Messages(), Log(), new UnitOfWork(_db)).HandleAsync();

        Assert.Equal(ContractDraftStatus.Cancelled, _db.ContractDrafts.Single().Status);
        Assert.Contains(_db.Notifications, n => n.RecipientId == customerId && n.Message.Contains("đã hủy"));
        Assert.Contains(_db.Notifications, n => n.RecipientId == ManagerId && n.Message.Contains("đã hủy"));
        Assert.Equal("Active", _db.Users.Single(u => u.UserId == customerId).Status); // can still sign in
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void The_transfer_days_of_the_policy_stay_between_1_and_30(int days) =>
        Assert.Throws<BusinessRuleException>(() => ConfigurationPolicy.ValidateEventPolicy(EventPolicy.Default with { DepositTransferDays = days }, null, Today));
}
