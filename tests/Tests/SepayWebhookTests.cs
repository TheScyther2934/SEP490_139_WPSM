using System.Security.Cryptography;
using System.Text;
using Application.UseCases.ContractDrafts;
using Application.UseCases.Payments;
using Domain.Entities;
using Domain.Rules;
using Domain.Services;
using Infrastructure.Auditing;
using Infrastructure.Persistence;
using Infrastructure.UseCases;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Tests;

/// <summary>
/// SePay webhook: signature (HMAC or API key), duplicate guard, raw transaction saved; matching by transfer code with every case:
/// exact amount pays the deposit, more flags a refund, less / no code / several codes / unknown code / paid / cancelled open an issue.
/// </summary>
public sealed class SepayWebhookTests : IDisposable
{
    private const string Secret = "whsec-test-1234567890";
    private static readonly string Key = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private readonly WpsmDbContext _db = TestFixtures.NewDb();
    private readonly RecordingNotifier _notifier = new();

    private sealed class RecordingNotifier : IPaymentNotifier
    {
        public List<PaymentChange> Changes { get; } = [];
        public Task PaymentChangedAsync(PaymentChange change, CancellationToken cancellationToken = default) { Changes.Add(change); return Task.CompletedTask; }
    }

    private sealed class SystemActor : IAuditActor
    {
        public int? UserId => null;
        public string? Name => "Hệ thống";
        public string? Email => null;
        public string? Role => "System";
        public string? IpAddress => null;
    }

    public SepayWebhookTests()
    {
        _db.Users.Add(TestFixtures.NewUser(4, "Admin", "ketoan@test.local", "Kế toán"));
        _db.Halls.Add(TestFixtures.NewHall());
        _db.Slots.Add(TestFixtures.NewSlot());
        _db.Users.Add(TestFixtures.NewUser(2, "Manager", "manager@test.local", "Quản lý"));
        _db.PaymentAccounts.Add(new PaymentAccount { PaymentAccountId = 1, BankBin = "970422", BankName = "MB Bank", AccountNumber = "888010603888",
            AccountHolder = "NGUYEN QUOC CUONG", IsActive = true, CreatedBy = 4, CreatedAt = DateTime.UtcNow });
        _db.SaveChanges();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:SecretsKey"] = Key }).Build();
        var protector = new Infrastructure.Payments.AesGcmSecretProtector(config);
        _db.SystemSettings.Add(new SystemSetting { SettingKey = Infrastructure.Payments.SepaySettingsStore.WebhookSecretKey, SettingValue = protector.Protect(Secret), UpdatedAt = DateTime.UtcNow });
        _db.SaveChanges();
        _config = config;
    }

    private readonly IConfiguration _config;
    public void Dispose() => _db.Dispose();

    private ReceiveSepayWebhook Receive() => new(new BankTransactionStore(_db),
        new Infrastructure.Payments.SepaySettingsStore(_db, new Infrastructure.Payments.AesGcmSecretProtector(_config), _config), new PaymentLogWriter(_db, new SystemActor()),
        new UnitOfWork(_db));
    private MatchBankTransaction Match() => new(new BankTransactionStore(_db), new PaymentLogWriter(_db, new SystemActor()), _notifier, new UnitOfWork(_db));

    private PaymentRequest Request(string code, decimal amount, string status = "Issued", string? cancelKind = null)
    {
        var draft = new ContractDraft { Payload = "{}", CoupleName = "Khách", CustomerEmail = "k@test.vn", HallId = 1, SlotId = 1, EventDate = VietnamTime.GetVietnamToday().AddDays(30),
            ContractValue = amount * 4, DepositAmount = amount, ManagerId = 2, CreatedBy = 4, CreatedAt = DateTime.UtcNow, Status = ContractDraftStatus.Issued,
            IssuedAt = DateTime.UtcNow, PriceDay = VietnamTime.GetVietnamToday(), HoldUntil = DateTime.UtcNow.AddDays(3) };
        _db.ContractDrafts.Add(draft);
        _db.SaveChanges();
        var request = PaymentRequest.NewDeposit(code, draft.ContractDraftId, amount, _db.PaymentAccounts.Single(), draft.HoldUntil!.Value, 4, DateTime.UtcNow);
        if (status == PaymentRequestStatus.Cancelled) request.Cancel(cancelKind ?? CancelKinds.Expired, "Hết hạn", null, DateTime.UtcNow);
        if (status == PaymentRequestStatus.Paid) request.ConfirmCash(4, DateTime.UtcNow);
        _db.PaymentRequests.Add(request);
        _db.SaveChanges();
        return request;
    }

    private static string Body(long id, decimal amount, string content, string type = "in", string account = "888010603888") =>
        $$"""{"gateway":"MBBank","transactionDate":"2026-12-03 13:03:00","accountNumber":"{{account}}","subAccount":null,"code":null,"content":"{{content}}","transferType":"{{type}}","description":"BankAPINotify {{content}}","transferAmount":{{amount}},"referenceCode":"FT{{id}}","accumulated":0,"id":{{id}}}""";

    private static WebhookCall Signed(string body, long? at = null, string secret = Secret)
    {
        var ts = (at ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds()).ToString();
        var hex = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{ts}.{body}"))).ToLowerInvariant();
        return new WebhookCall(body, $"sha256={hex}", ts, null, "45.57.137.67");
    }

    private async Task<int?> Deliver(string body)
    {
        var result = await Receive().HandleAsync(Signed(body), "test");
        Assert.True(result.Accepted, result.Reason);
        if (result.TransactionId is { } id) await Match().HandleAsync(id, "test");
        return result.TransactionId;
    }

    private ReconcileSepay Reconcile(SepayTests.FakeSepay sepay, bool withToken = true)
    {
        var protector = new Infrastructure.Payments.AesGcmSecretProtector(_config);
        if (withToken && !_db.SystemSettings.Any(s => s.SettingKey == Infrastructure.Payments.SepaySettingsStore.TokenKey))
        {
            _db.SystemSettings.Add(new SystemSetting { SettingKey = Infrastructure.Payments.SepaySettingsStore.TokenKey, SettingValue = protector.Protect("TOKEN-RECONCILE-123456"), UpdatedAt = DateTime.UtcNow });
            _db.SaveChanges();
        }
        return new ReconcileSepay(new Infrastructure.Payments.SepaySettingsStore(_db, protector, _config), sepay, new BankTransactionStore(_db), new BankTransactionStore(_db),
            new PaymentLogWriter(_db, new SystemActor()), new UnitOfWork(_db));
    }

    private static SepayTransaction Listed(string id, decimal amount, string content, string account = "888010603888") =>
        new(id, "MBBank", "2026-12-03 13:03:00", account, null, null, content, "in", amount, null, $"FT{id}", content, $"{{\"id\":\"{id}\"}}");

    [Fact]
    public async Task Reconciliation_stores_a_missed_transfer_once_and_it_pays_the_request()
    {
        var request = Request("MSKDC00000021RRRR", 3600);
        await Deliver(Body(500, 3600, "MSKDC00000099XXXX")); // the webhook did arrive for this one
        var sepay = new SepayTests.FakeSepay();
        sepay.Transactions.Add(Listed("500", 3600, "MSKDC00000099XXXX"));
        sepay.Transactions.Add(Listed("501", 3600, "CT MSKDC00000021RRRR"));

        var report = await Reconcile(sepay).HandleAsync(byPerson: true, "rc-1");
        Assert.Equal((2, 1, (string?)null), (report.Fetched, report.Added, report.Error));
        var missed = _db.BankTransactions.Single(t => t.ProviderTransactionId == "501");
        Assert.Equal((BankTransactionSource.Reconcile, BankMatchStatus.Pending), (missed.Source, missed.MatchStatus));
        Assert.Equal([missed.BankTransactionId], report.ToMatch);
        foreach (var id in report.ToMatch) await Match().HandleAsync(id, "rc-1");
        _db.Entry(request).Reload();
        Assert.Equal((PaymentRequestStatus.Paid, BankVerification.Verified), (request.Status, request.BankVerification));

        var again = await Reconcile(sepay).HandleAsync(byPerson: false, "rc-2");
        Assert.Equal((0, 0), (again.Added, again.ToMatch.Count));
        Assert.Equal(2, _db.PaymentLogs.Count(l => l.Action == PaymentLogActions.ReconcileRun));
    }

    [Fact]
    public async Task Reconciliation_matches_again_a_transaction_left_pending_and_reports_sepay_down()
    {
        var result = await Receive().HandleAsync(Signed(Body(600, 3600, "MSKDC00000022PPPP")), "t"); // stored, matching never ran
        var tx = _db.BankTransactions.Single(t => t.BankTransactionId == result.TransactionId);
        tx.ReceivedAt = DateTime.UtcNow.AddMinutes(-10);
        _db.SaveChanges();

        var report = await Reconcile(new SepayTests.FakeSepay { Down = true }).HandleAsync(byPerson: false, "rc-3");
        Assert.Equal("Không kết nối được SePay.", report.Error);
        Assert.Equal([tx.BankTransactionId], report.ToMatch);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.ReconcileRun && l.Message.Contains("không chạy được"));
    }

    [Fact]
    public async Task Reconciliation_by_hand_without_a_token_says_so()
    {
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => Reconcile(new SepayTests.FakeSepay(), withToken: false).HandleAsync(byPerson: true, "rc-4"));
        Assert.Contains("token", error.Message);
        Assert.Single(_db.PaymentLogs, l => l.Action == PaymentLogActions.ReconcileRun);
    }

    [Fact]
    public void Signatures_follow_the_sepay_spec()
    {
        var body = Body(1, 1000, "MSKDC00000001ABCD");
        var call = Signed(body, 1_700_000_000);
        Assert.True(SepayPolicy.IsValidHmac(Secret, call.Timestamp, body, call.Signature, 1_700_000_100));
        Assert.False(SepayPolicy.IsValidHmac(Secret, call.Timestamp, body, call.Signature, 1_700_000_400)); // older than 5 minutes
        Assert.False(SepayPolicy.IsValidHmac("other-secret", call.Timestamp, body, call.Signature, 1_700_000_100));
        Assert.False(SepayPolicy.IsValidHmac(Secret, call.Timestamp, body + " ", call.Signature, 1_700_000_100)); // body changed
        Assert.True(SepayPolicy.IsValidApiKey(Secret, $"Apikey {Secret}"));
        Assert.False(SepayPolicy.IsValidApiKey(Secret, $"Bearer {Secret}"));
        Assert.Equal(new DateTime(2026, 12, 3, 6, 3, 0), SepayPolicy.TransactionDateUtc("2026-12-03 13:03:00"));
    }

    [Fact]
    public async Task A_bad_or_missing_signature_is_refused_and_logged_and_nothing_is_saved()
    {
        var body = Body(10, 3600, "MSKDC00000001ABCD");
        Assert.Equal(401, (await Receive().HandleAsync(Signed(body, secret: "wrong-secret-123"), "t")).StatusCode);
        Assert.Equal(401, (await Receive().HandleAsync(new WebhookCall(body, null, null, null, "1.2.3.4", ["Content-Type"]), "t")).StatusCode);
        Assert.Equal(200, (await Receive().HandleAsync(new WebhookCall(body, null, null, $"Apikey {Secret}", "1.2.3.4"), "t")).StatusCode);
        Assert.Single(_db.BankTransactions);
        var rejected = _db.PaymentLogs.Where(l => l.Action == PaymentLogActions.WebhookRejected).ToList();
        Assert.Equal(2, rejected.Count);
        Assert.Contains("\"headers\":[\"Content-Type\"]", rejected[1].Detail);
        Assert.DoesNotContain(Secret, string.Concat(rejected.Select(l => l.Detail)));
    }

    [Fact]
    public async Task The_exact_amount_pays_the_deposit_once_and_a_retry_adds_nothing()
    {
        var request = Request("MSKDC00000002TAKB", 3600);

        await Deliver(Body(104518428, 3600, "MBVCB.123.MSKDC00000002TAKB.CT tu NGUYEN VAN A"));
        await Deliver(Body(104518428, 3600, "MBVCB.123.MSKDC00000002TAKB.CT tu NGUYEN VAN A")); // SePay retry

        Assert.Single(_db.BankTransactions);
        var tx = _db.BankTransactions.Single();
        Assert.Equal((BankMatchStatus.Matched, (int?)request.PaymentRequestId), (tx.MatchStatus, tx.PaymentRequestId));
        _db.Entry(request).Reload();
        Assert.Equal((PaymentRequestStatus.Paid, PaymentMethods.Bank, BankVerification.Verified, 0m), (request.Status, request.PaidMethod, request.BankVerification, request.OverpaidAmount));
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.WebhookDuplicate);
        Assert.Contains(_notifier.Changes, c => c.PaymentCode == "MSKDC00000002TAKB" && c.Status == PaymentRequestStatus.Paid);
        Assert.Empty(_db.PaymentIssues);
    }

    [Fact]
    public async Task More_than_asked_pays_and_flags_the_excess_for_refund()
    {
        var request = Request("MSKDC00000003AAAA", 3600);
        await Deliver(Body(2, 5000, "MSKDC00000003AAAA"));
        _db.Entry(request).Reload();
        Assert.Equal((PaymentRequestStatus.Paid, 1400m, RefundStatus.Pending), (request.Status, request.OverpaidAmount, request.RefundStatus));
        Assert.Single(_db.PaymentIssues, i => i.Kind == PaymentIssueKinds.Overpaid && i.Amount == 1400m);
    }

    [Theory]
    [InlineData(2000, "MSKDC00000004BBBB", PaymentIssueKinds.Underpaid)]
    [InlineData(3600, "chuyen tien coc", PaymentIssueKinds.UnmatchedTransfer)]
    [InlineData(3600, "MSKDC00000004BBBB MSKDC00000009ZZZZ", PaymentIssueKinds.UnmatchedTransfer)]
    [InlineData(3600, "MSKDC00000099CCCC", PaymentIssueKinds.UnmatchedTransfer)]
    public async Task Anything_but_the_exact_case_opens_an_issue_and_leaves_the_request_waiting(int amount, string content, string kind)
    {
        var request = Request("MSKDC00000004BBBB", 3600);
        await Deliver(Body(3, amount, content));
        _db.Entry(request).Reload();
        Assert.Equal(PaymentRequestStatus.Issued, request.Status);
        Assert.Equal(BankMatchStatus.Unmatched, _db.BankTransactions.Single().MatchStatus);
        Assert.Single(_db.PaymentIssues, i => i.Kind == kind);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.IssueOpened);
    }

    [Fact]
    public async Task Money_on_a_paid_or_cancelled_request_opens_an_issue_and_money_out_or_elsewhere_is_ignored()
    {
        Request("MSKDC00000005DDDD", 3600, PaymentRequestStatus.Paid);
        Request("MSKDC00000006EEEE", 3600, PaymentRequestStatus.Cancelled);
        await Deliver(Body(4, 3600, "MSKDC00000005DDDD"));
        await Deliver(Body(5, 3600, "MSKDC00000006EEEE"));
        await Deliver(Body(6, 3600, "MSKDC00000005DDDD", type: "out"));
        await Deliver(Body(7, 3600, "MSKDC00000005DDDD", account: "999999999"));

        Assert.Contains(_db.PaymentIssues, i => i.Kind == PaymentIssueKinds.DoublePayment);
        Assert.Contains(_db.PaymentIssues, i => i.Kind == PaymentIssueKinds.PaidAfterHold && i.Severity == PaymentIssueSeverity.Critical);
        Assert.Equal(2, _db.BankTransactions.Count(t => t.MatchStatus == BankMatchStatus.Ignored));
    }

    [Fact]
    public async Task A_paid_deposit_waits_for_the_signed_contract_and_is_never_expired_or_cancelled()
    {
        var request = Request("MSKDC00000007FFFF", 3600);
        await Deliver(Body(8, 3600, "MSKDC00000007FFFF"));
        var draft = _db.ContractDrafts.Single();
        draft.HoldUntil = DateTime.UtcNow.AddDays(-1);
        _db.SaveChanges();

        var store = new ContractDraftStore(_db, new NullFiles());
        Assert.Empty(await store.GetIssuedHeldBeforeAsync(DateTime.UtcNow));
        await Assert.ThrowsAsync<BusinessRuleException>(() => new CancelContractDraft(store, new PaymentLogWriter(_db, new SystemActor()), new UnitOfWork(_db))
            .HandleAsync(draft.ContractDraftId, "Khách đổi ý rồi", 4));
        Assert.NotNull(await store.GetPaidUnconvertedDepositAsync(draft.ContractDraftId));
    }

    // ---- Payment issues (step 4): the Accountant assigns, merges, refunds, closes; critical issues are reminded. ----

    private sealed class EvidenceFiles(WpsmDbContext db) : Application.Persistence.IFileService
    {
        public int Stored { get; private set; }
        private async Task<Application.Persistence.StoredFileView> Save(int? projectId, string folder, string purpose, string name, byte[] content, int? by, CancellationToken ct)
        {
            Stored++;
            var file = new StoredFile { FileId = Guid.NewGuid(), ProjectId = projectId, Purpose = purpose, StorageKey = $"{folder}/{Stored}.jpg", OriginalName = name,
                ContentType = "image/jpeg", SizeBytes = content.Length, UploadedBy = by, UploadedAt = DateTime.UtcNow };
            db.StoredFiles.Add(file);
            await db.SaveChangesAsync(ct);
            return new Application.Persistence.StoredFileView(file.FileId, purpose, name, file.ContentType, file.SizeBytes, file.UploadedAt) { StorageKey = file.StorageKey };
        }
        public Task<Application.Persistence.StoredFileView> StoreAsync(int projectId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) =>
            Save(projectId, $"p{projectId}", purpose, originalName, content, uploadedBy, ct);
        public Task<Application.Persistence.StoredFileView> StoreForPaymentIssueAsync(int issueId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) =>
            Save(null, $"payment-issues/{issueId}", purpose, originalName, content, uploadedBy, ct);
        public Task<Application.Persistence.StoredFileView> StoreForDraftAsync(int draftId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.StoredFileView?> UploadAsync(Application.Persistence.FileUploadCommand command, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.SignedFileUrl?> GetSignedUrlAsync(Guid fileId, int userId, string? role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.FileContent?> OpenSignedAsync(Guid fileId, long expires, string signature, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.FileContent?> OpenAsync(string storageKey, string contentType, string fileName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default) => throw new NotSupportedException();
    }

    private sealed class RecordingIssueMessages : IPaymentIssueMessages
    {
        public List<int> Reminded { get; } = [];
        public Task CriticalIssueReminderAsync(PaymentIssue issue, CancellationToken cancellationToken = default) { Reminded.Add(issue.PaymentIssueId); return Task.CompletedTask; }
    }

    private PaymentIssueStore IssueStore() => new(_db, new EvidenceFiles(_db));
    private PaymentLogWriter Log() => new(_db, new SystemActor());
    private static Application.Persistence.UploadedFile Photo() => new("chung-tu.jpg", [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3]);
    private int IssueOf(int? transactionId) => _db.PaymentIssues.Single(i => i.BankTransactionId == transactionId).PaymentIssueId;

    [Fact]
    public async Task Two_transfers_without_the_code_are_merged_into_the_request_and_both_issues_close()
    {
        var request = Request("MSKDC00000021MRGE", 3600);
        var first = await Deliver(Body(201, 2000, "chuyen tien coc dot 1"));
        var second = await Deliver(Body(202, 1600, "chuyen tien coc dot 2"));
        Assert.Equal(2, _db.PaymentIssues.Count(i => i.Kind == PaymentIssueKinds.UnmatchedTransfer && i.Status == PaymentIssueStatus.Open));
        var assign = new AssignTransferToRequest(IssueStore(), Log(), _notifier, new UnitOfWork(_db));

        // One transfer alone is not enough: no partial payment.
        var short1 = await Assert.ThrowsAsync<BusinessRuleException>(() => assign.HandleAsync(IssueOf(first), new AssignTransferCommand("MSKDC00000021MRGE", null, null), 4));
        Assert.Contains("Chưa đủ", short1.Message);

        var result = await assign.HandleAsync(IssueOf(first), new AssignTransferCommand("mskdc00000021mrge", [IssueOf(second)], "Khách chuyển hai lần"), 4);
        Assert.Equal(request.ContractDraftId, result!.PaidDraftId);
        _db.Entry(request).Reload();
        Assert.Equal((PaymentRequestStatus.Paid, PaymentMethods.Bank, 3600m, 0m), (request.Status, request.PaidMethod, request.ReceivedAmount!.Value, request.OverpaidAmount));
        Assert.All(_db.BankTransactions.ToList(), t => Assert.Equal((BankMatchStatus.Matched, (int?)request.PaymentRequestId), (t.MatchStatus, t.PaymentRequestId)));
        Assert.All(_db.PaymentIssues.ToList(), i => Assert.Equal(PaymentIssueStatus.Resolved, i.Status));
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.TransactionMatched && l.Message.Contains("2 giao dịch"));

        // Closed issues are never reopened, and the money is not assigned twice.
        await Assert.ThrowsAsync<BusinessRuleException>(() => assign.HandleAsync(IssueOf(first), new AssignTransferCommand("MSKDC00000021MRGE", null, null), 4));
        await Assert.ThrowsAsync<BusinessRuleException>(() => new TakePaymentIssue(IssueStore(), Log(), new UnitOfWork(_db)).HandleAsync(IssueOf(second), 4));
    }

    [Fact]
    public async Task Assigning_more_than_asked_opens_an_overpaid_issue_refunded_only_with_proof_and_the_exact_amount()
    {
        var request = Request("MSKDC00000022OVER", 3600);
        var tx = await Deliver(Body(203, 4000, "coc tiec cuoi"));
        await new AssignTransferToRequest(IssueStore(), Log(), _notifier, new UnitOfWork(_db))
            .HandleAsync(IssueOf(tx), new AssignTransferCommand("MSKDC00000022OVER", null, null), 4);
        _db.Entry(request).Reload();
        Assert.Equal((400m, RefundStatus.Pending), (request.OverpaidAmount, request.RefundStatus));
        var overpaid = _db.PaymentIssues.Single(i => i.Kind == PaymentIssueKinds.Overpaid);
        Assert.Equal(PaymentIssueStatus.Open, overpaid.Status);

        var refund = new RecordPaymentRefund(IssueStore(), Log(), new UnitOfWork(_db));
        Assert.Contains("chứng từ", (await Assert.ThrowsAsync<BusinessRuleException>(() => refund.HandleAsync(overpaid.PaymentIssueId, new RefundCommand(400, null, null), 4))).Message);
        Assert.Contains("phải đúng", (await Assert.ThrowsAsync<BusinessRuleException>(() => refund.HandleAsync(overpaid.PaymentIssueId, new RefundCommand(300, null, Photo()), 4))).Message);

        Assert.True(await refund.HandleAsync(overpaid.PaymentIssueId, new RefundCommand(400, "Chuyển lại MB Bank", Photo()), 4));
        _db.Entry(request).Reload();
        _db.Entry(overpaid).Reload();
        Assert.Equal((RefundStatus.Refunded, PaymentIssueStatus.Resolved), (request.RefundStatus, overpaid.Status));
        Assert.Contains(_db.PaymentEvidences, e => e.Kind == PaymentEvidenceKinds.RefundProof && e.PaymentIssueId == overpaid.PaymentIssueId && e.PaymentRequestId == request.PaymentRequestId);
        Assert.Contains(_db.PaymentLogs, l => l.Action == PaymentLogActions.Refunded);
    }

    [Fact]
    public async Task Money_that_belongs_to_no_request_is_refunded_whole_and_the_transfer_set_aside()
    {
        var tx = await Deliver(Body(204, 1500, "nham tai khoan"));
        var issueId = IssueOf(tx);
        var refund = new RecordPaymentRefund(IssueStore(), Log(), new UnitOfWork(_db));
        Assert.True(await refund.HandleAsync(issueId, new RefundCommand(1500, null, Photo()), 4));
        var t = _db.BankTransactions.Single();
        Assert.Equal(BankMatchStatus.Ignored, t.MatchStatus);
        Assert.Equal(PaymentIssueStatus.Resolved, _db.PaymentIssues.Single().Status);
        // Nothing left to refund.
        await Assert.ThrowsAsync<BusinessRuleException>(() => refund.HandleAsync(issueId, new RefundCommand(1500, null, Photo()), 4));
    }

    [Fact]
    public async Task A_manual_issue_needs_a_listed_kind_and_closing_needs_a_written_resolution()
    {
        var request = Request("MSKDC00000023MANU", 3600);
        var open = new OpenPaymentIssue(IssueStore(), Log(), _notifier, new UnitOfWork(_db));
        await Assert.ThrowsAsync<BusinessRuleException>(() => open.HandleAsync(new OpenPaymentIssueCommand("Overpaid", null, "Tiêu đề đủ dài", "Chi tiết", null, null, null), 4));
        await Assert.ThrowsAsync<BusinessRuleException>(() => open.HandleAsync(new OpenPaymentIssueCommand(PaymentIssueKinds.MissedWebhook, null, "Khách báo", "x", "MSKDC9", null, null), 4));

        var id = await open.HandleAsync(new OpenPaymentIssueCommand(PaymentIssueKinds.MissedWebhook, PaymentIssueSeverity.Critical, "Khách báo đã chuyển",
            "Khách gửi ảnh chuyển khoản, SePay chưa báo", "mskdc00000023manu", 3600, Photo()), 4);
        var issue = _db.PaymentIssues.Single(i => i.PaymentIssueId == id);
        Assert.Equal((request.PaymentRequestId, 4, PaymentIssueSeverity.Critical), (issue.PaymentRequestId!.Value, issue.AssignedTo!.Value, issue.Severity));
        Assert.Single(_db.PaymentEvidences.Where(e => e.PaymentIssueId == id && e.Kind == PaymentEvidenceKinds.IssueEvidence));

        var resolve = new ResolvePaymentIssue(IssueStore(), Log(), new UnitOfWork(_db));
        await Assert.ThrowsAsync<BusinessRuleException>(() => resolve.HandleAsync(id, "ok", 4));
        Assert.True(await resolve.HandleAsync(id, "Tiền đã về sau 2 giờ, SePay khớp tự động.", 4));
        Assert.Equal(PaymentIssueStatus.Resolved, _db.PaymentIssues.Single(i => i.PaymentIssueId == id).Status);
        await Assert.ThrowsAsync<BusinessRuleException>(() => new AddPaymentIssueEvidence(IssueStore(), Log(), new UnitOfWork(_db)).HandleAsync(id, Photo(), null, 4));
    }

    [Fact]
    public async Task Critical_issues_open_for_a_day_are_reminded_once_a_day()
    {
        var now = DateTime.UtcNow;
        var old = PaymentIssue.Open(PaymentIssueKinds.PaidAfterCancel, PaymentIssueSeverity.Critical, "Tiền vào phiếu đã hủy", "Chi tiết", null, now.AddHours(-25));
        var fresh = PaymentIssue.Open(PaymentIssueKinds.PaidAfterCancel, PaymentIssueSeverity.Critical, "Mới mở", "Chi tiết", null, now.AddHours(-2));
        var normal = PaymentIssue.Open(PaymentIssueKinds.Underpaid, PaymentIssueSeverity.Normal, "Thường", "Chi tiết", null, now.AddDays(-3));
        _db.PaymentIssues.AddRange(old, fresh, normal);
        _db.SaveChanges();
        var messages = new RecordingIssueMessages();
        var remind = new RemindCriticalPaymentIssues(IssueStore(), messages, Log(), new UnitOfWork(_db));
        Assert.Equal(1, await remind.HandleAsync());
        Assert.Equal(0, await remind.HandleAsync());
        Assert.Equal([old.PaymentIssueId], messages.Reminded);
    }

    private sealed class NullFiles : Application.Persistence.IFileService
    {
        public Task<Application.Persistence.StoredFileView> StoreAsync(int projectId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.StoredFileView> StoreForPaymentIssueAsync(int issueId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.StoredFileView> StoreForDraftAsync(int draftId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.StoredFileView?> UploadAsync(Application.Persistence.FileUploadCommand command, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.SignedFileUrl?> GetSignedUrlAsync(Guid fileId, int userId, string? role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.FileContent?> OpenSignedAsync(Guid fileId, long expires, string signature, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.FileContent?> OpenAsync(string storageKey, string contentType, string fileName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
