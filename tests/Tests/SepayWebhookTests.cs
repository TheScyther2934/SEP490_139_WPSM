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

    private sealed class NullFiles : Application.Persistence.IFileService
    {
        public Task<Application.Persistence.StoredFileView> StoreAsync(int projectId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.StoredFileView> StoreForDraftAsync(int draftId, string purpose, string originalName, byte[] content, int? uploadedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.StoredFileView?> UploadAsync(Application.Persistence.FileUploadCommand command, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.SignedFileUrl?> GetSignedUrlAsync(Guid fileId, int userId, string? role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.FileContent?> OpenSignedAsync(Guid fileId, long expires, string signature, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Application.Persistence.FileContent?> OpenAsync(string storageKey, string contentType, string fileName, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<byte[]?> ReadAsync(string storageKey, CancellationToken ct = default) => throw new NotSupportedException();
    }
}
